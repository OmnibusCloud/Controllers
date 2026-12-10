using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The settled state of a <c>replay</c>'s certificate, read from its ledger: each step of the pipeline from its
/// packages' rulings (<see cref="ProofReplayRulings"/>), null when it never ran; the binding of every answer taken in.
/// The certificate, the report and the integrity document are all written from this state by the model's one
/// settlement, so no document reads the copies another way.
/// </summary>
internal static class ProofReplayState
{
    #region Functions

    /// <summary>The settled state of a run's steps.</summary>
    /// <param name="ledger">The run's ledger, every round in.</param>
    /// <returns>The state.</returns>
    public static ProofCertificateStateData Of(ProofReplayLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var inputs = ledger.Data.Inputs;
        var state = new ProofCertificateStateData
        {
            Form = inputs.Manifest.Form,
            Stages = Stages(inputs.Options.Stages),
            ProfilePinned = ledger.Pinned,
            Binding = Binding(ledger),
            Profile = ledger.Pinned ? null : One(ledger, ProofReplayStep.PROFILE, ProofResultWords.PROFILE),
            ChallengeExport = One(ledger, ProofReplayStep.CHALLENGE, ProofResultWords.CHALLENGE_EXPORT),
            ExportCompiled = One(ledger, ProofReplayStep.EXPORT, ProofResultWords.EXPORT_COMPILED),
            StatementCheck = One(ledger, ProofReplayStep.EXPORT, ProofRunWords.STATEMENT_CHECK),
            Fast = Fast(ledger, ProofReplayRulings.Of(ledger, ProofReplayStep.MODULES, ProofResultWords.FAST)),
            Compare = One(ledger, ProofReplayStep.FULL, ProofResultWords.COMPARE),
            Kernel = One(ledger, ProofReplayStep.FULL, ProofResultWords.KERNEL),
            DefinesNotation = ProofChallengeModules.DefinesNotation(inputs.Challenge.Modules)
        };

        // The caps are the host's own: they ran when the full stage was planned, refused or not.
        var full = ledger.Round(ProofReplayStep.FULL, again: false);
        if (full is not null && (full.Refusal.Length > 0 || full.Packages.Count > 0))
        {
            state.Caps = new ProofStepData
            {
                Step = ProofRunRefusals.CAPS,
                Execution = ProofResultWords.COMPLETED,
                Outcome = full.Refusal.Length > 0 ? ProofResultWords.UNDETERMINED : ProofResultWords.ACCEPTED,
                Refusal = full.Refusal
            };
        }

        state.Precheck = Precheck(ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, ProofResultWords.COMPARE)
            .Concat(ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, ProofResultWords.KERNEL)).ToList());
        return state;
    }

    /// <summary>A step's state from one package's ruling.</summary>
    /// <param name="entry">The package and its ruling.</param>
    /// <param name="step">The step's word in the state.</param>
    /// <returns>The step.</returns>
    public static ProofStepData Step(ProofReplayEntry entry, string step)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var ruling = entry.Ruling;
        var data = new ProofStepData
        {
            Step = step,
            Execution = ruling.Execution,
            Outcome = ProofResultWords.UNDETERMINED,
            SettledBy = ruling.SettledBy,
            Dispute = ruling.Dispute,
            CopiesAsked = ruling.CopiesAsked,
            CopiesCompleted = ruling.CopiesCompleted,
            MachinesAgreed = ruling.MachinesAgreed
        };

        if (ruling.Settled is { } settled)
        {
            (data.Outcome, data.Refusal) = Answer(settled.Copy, entry.Verification);
            data.Axioms = Axioms(settled.Copy, entry.Verification);
            return data;
        }

        if (ruling.Standing)
        {
            // A profile's or a challenge's export's copies that two more machines did not settle are a refusal of the input.
            data.Execution = ProofResultWords.COMPLETED;
            data.Refusal = entry.Verification switch
            {
                ProofResultWords.PROFILE => ProofRunRefusals.PROFILE_UNAVAILABLE,
                ProofResultWords.CHALLENGE_EXPORT => ProofRunRefusals.CHALLENGE_MISMATCH,
                _ => ""
            };
            return data;
        }

        // Mathlib's cache lacks the revision: every machine said so.
        if (entry.Verification == ProofResultWords.PROFILE && ProfileUnavailable(ruling))
        {
            data.Execution = ProofResultWords.COMPLETED;
            data.Refusal = ProofRunRefusals.PROFILE_UNAVAILABLE;
            data.SettledBy = ruling.FirstCopies.Count(view => view.Fault == ProofResultWords.PROFILE_UNAVAILABLE) >= ProofReplayRuling.MAJORITY ? ProofRunWords.COPIES : ProofRunWords.ONE_COPY;
        }

        return data;
    }

    /// <summary>The run's binding: every answer taken in bound, none, some, or nothing came back.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>A word of <see cref="ProofRunWords.BINDINGS"/>.</returns>
    public static string Binding(ProofReplayLedger ledger)
    {
        var answers = ledger.Data.Rounds.SelectMany(round => round.Answers).ToList();
        if (answers.Count == 0)
            return ProofRunWords.NONE;

        var bound = answers.Count(answer => answer.Bound);
        return bound == answers.Count ? ProofRunWords.BOUND : bound == 0 ? ProofRunWords.UNBOUND : ProofRunWords.MIXED;
    }

    #endregion

    #region Tools

    private static ProofStepData? One(ProofReplayLedger ledger, ProofReplayStep step, string verification)
    {
        var entries = ProofReplayRulings.Of(ledger, step, verification);
        if (entries.Count == 0)
            return null;

        // The statement check ran only on copies whose export reached it: none, and it never ran.
        var entry = entries[0];
        if (verification == ProofRunWords.STATEMENT_CHECK && entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []).All(view => !view.IsAnswer && !view.RanAndFailed))
            return null;

        var data = Step(entry, verification);
        if (verification != ProofRunWords.STATEMENT_CHECK)
            ProofReplayUnheld.Note(data, ledger, entries);

        return data;
    }

    /// <summary>The fast stage from its batches: a refusal of the files, else a rejection, else a dispute that stands, else a batch without an answer, else every batch accepted.</summary>
    private static ProofStepData? Fast(ProofReplayLedger ledger, List<ProofReplayEntry> batches)
    {
        if (batches.Count == 0)
            return null;

        var steps = batches.Select(batch => Step(batch, ProofResultWords.FAST)).ToList();
        var deciding = steps.Find(step => step.Execution == ProofResultWords.COMPLETED && step.Refusal.Length > 0)
                       ?? steps.Find(step => step.Execution == ProofResultWords.COMPLETED && step.Outcome == ProofResultWords.KERNEL_REJECTED && step.SettledBy.Length > 0)
                       ?? steps.Find(step => ProofRunWords.DISPUTES_STANDING.Contains(step.Dispute, StringComparer.Ordinal))
                       ?? steps.Find(step => step.Execution != ProofResultWords.COMPLETED)
                       ?? steps.Find(step => step.Outcome != ProofResultWords.ACCEPTED)
                       ?? steps[0];

        var settled = steps.Where(step => step.SettledBy.Length > 0).ToList();
        var fast = new ProofStepData
        {
            Step = ProofResultWords.FAST,
            Execution = deciding.Execution,
            Outcome = deciding.Outcome,
            Refusal = deciding.Refusal,
            Dispute = ProofRunWords.DISPUTES_STANDING.Contains(deciding.Dispute, StringComparer.Ordinal) ? deciding.Dispute : steps.Any(step => step.Dispute == ProofRunWords.RESOLVED) ? ProofRunWords.RESOLVED : "",
            SettledBy = settled.Count == 0 ? "" : settled.Any(step => step.SettledBy == ProofRunWords.ONE_COPY) ? ProofRunWords.ONE_COPY
                : settled.Any(step => step.SettledBy == ProofRunWords.DISPUTE) ? ProofRunWords.DISPUTE : ProofRunWords.COPIES,
            CopiesAsked = steps.Sum(step => step.CopiesAsked),
            CopiesCompleted = steps.Sum(step => step.CopiesCompleted),
            MachinesAgreed = settled.Count == 0 ? 0 : settled.Min(step => step.MachinesAgreed)
        };

        ProofReplayUnheld.Note(fast, ledger, batches);
        return fast;
    }

    /// <summary>
    /// The pre-check every copy of <c>compare</c> and <c>kernel</c> runs first: settled on the answers of the copies that
    /// ran it, whatever came after it, as their verifications settle answers (two equal ones of one fan-out); null when
    /// no copy reached it.
    /// </summary>
    private static ProofStepData? Precheck(List<ProofReplayEntry> entries)
    {
        var copies = entries.SelectMany(entry => entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []))
            .Where(view => view.Copy.Verification is { FaultCode.Length: 0, Precheck: not null })
            .ToList();
        if (copies.Count == 0)
            return null;

        var groups = copies.GroupBy(view => Refusal(view.Copy.Verification!) + " " + ProofReplayKeys.Precheck(view.Copy.Verification!.Precheck)).OrderByDescending(group => group.Count()).ToList();
        var leader = groups[0].ToList();
        var standing = groups.Count > 1 && groups[1].Count() >= leader.Count;
        var machines = entries.Max(entry => entry.Ruling.Settled is null ? 0 : entry.Ruling.MachinesAgreed);
        var result = leader[0].Copy.Verification!;
        return new ProofStepData
        {
            Step = ProofRunRefusals.PRECHECK,
            Execution = ProofResultWords.COMPLETED,
            Outcome = standing || !result.Precheck!.IsAccepted || Refusal(result).Length > 0 ? ProofResultWords.UNDETERMINED : ProofResultWords.ACCEPTED,
            Refusal = standing ? "" : Refusal(result),
            Dispute = standing ? ProofRunWords.NO_MAJORITY : "",
            SettledBy = standing ? ProofRunWords.DISPUTE : leader.Count >= ProofReplayRuling.MAJORITY ? ProofRunWords.COPIES : ProofRunWords.ONE_COPY,
            CopiesAsked = entries.Sum(entry => entry.Ruling.CopiesAsked),
            CopiesCompleted = copies.Count,
            MachinesAgreed = standing ? 0 : Math.Max(machines, Math.Min(1, leader.Count(view => view.Bound)))
        };
    }

    /// <summary>The refusal of the export a verification's copy states: a pre-check code, or a mismatch of its identity.</summary>
    private static string Refusal(ProofVerificationResultData result)
    {
        if (result.Refusal is ProofRunRefusals.EXPORT_SIZE_MISMATCH or ProofRunRefusals.EXPORT_DIGEST_MISMATCH)
            return result.Refusal;

        return result.Precheck is { IsAccepted: false } precheck ? precheck.Verdict : "";
    }

    /// <summary>What a settled copy says, as a step's outcome and refusal.</summary>
    private static (string Outcome, string Refusal) Answer(ProofReplayCopyData copy, string verification)
    {
        switch (verification)
        {
            case ProofResultWords.PROFILE:
                return (ProofResultWords.ACCEPTED, "");
            case ProofResultWords.CHALLENGE_EXPORT:
                return copy.Challenge!.Refusal.Length > 0 ? (ProofResultWords.UNDETERMINED, ProofRunRefusals.CHALLENGE_ERROR) : (ProofResultWords.ACCEPTED, "");
            case ProofResultWords.EXPORT_COMPILED:
                var refusal = copy.Export!.Refusal;
                if (refusal.Length == 0)
                    return (ProofResultWords.ACCEPTED, "");

                return (ProofResultWords.UNDETERMINED, Files(refusal));
            case ProofRunWords.STATEMENT_CHECK:
                return (copy.Export!.CheckOutcome == ProofRunWords.PASSED ? ProofResultWords.ACCEPTED : copy.Export.CheckOutcome!, "");
            case ProofResultWords.FAST:
                return copy.Modules!.Refusal.Length > 0 ? (ProofResultWords.UNDETERMINED, Files(copy.Modules.Refusal)) : (copy.Modules.Outcome, "");
            default:
                var result = copy.Verification!;
                var stated = Refusal(result);
                return stated.Length > 0 ? (ProofResultWords.UNDETERMINED, stated) : (result.Outcome, "");
        }
    }

    /// <summary>
    /// The refusal a certificate states for what a node said of the compiled files: a pre-check's code as it is; Lean failing
    /// to load a file the node took, <c>load_error</c>; the archive the node refused before any program read it (a name, an
    /// entry or a size outside the rules, a file not listed or of another digest, a module the library holds),
    /// <c>compiled_invalid</c>.
    /// </summary>
    private static string Files(string refusal)
    {
        if (ProofRunRefusals.PRECHECK_CODES.Contains(refusal, StringComparer.Ordinal))
            return refusal;

        return refusal == ProofCompiledEndings.LOAD_ERROR ? ProofRunRefusals.LOAD_ERROR : ProofRunRefusals.COMPILED_INVALID;
    }

    /// <summary>The axioms a settled copy audited: the comparator's <c>usedAxioms</c> of a passed statement check, else the pre-check's.</summary>
    private static List<string> Axioms(ProofReplayCopyData copy, string verification)
    {
        return verification switch
        {
            ProofRunWords.STATEMENT_CHECK => ProofAxioms.Canonical(copy.Export!.AxiomsUsed ?? copy.Export.Precheck?.AxiomsUsed ?? []),
            ProofResultWords.COMPARE => ProofAxioms.UsedBy([copy.Verification!]),
            _ => []
        };
    }

    private static bool ProfileUnavailable(ProofReplayRuling ruling)
    {
        var views = ruling.FirstCopies.Concat(ruling.AgainCopies ?? []).ToList();
        return views.Count > 0 && views.All(view => view.Fault == ProofResultWords.PROFILE_UNAVAILABLE);
    }

    private static string Stages(ProofStages stages)
    {
        return stages switch
        {
            ProofStages.Fast => ProofRunWords.FAST,
            ProofStages.Both => ProofRunWords.BOTH,
            _ => ProofRunWords.FULL
        };
    }

    #endregion
}
