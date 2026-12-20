using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// What a <c>replay</c>'s integrity document and provenance are written from, counted from the ledger: the answers taken
/// and how they compared, the disputes and their causes, the lies (completed copies against the settled answer), the
/// copies that did not complete (never lies), what the round sent again was sent for, the results refused, the nodes'
/// faults, the binding of the results, the pre-check's disagreements, and every fan-out. Counts and records by
/// verification; never a machine.
/// </summary>
internal static class ProofReplayIntegrity
{
    #region Functions

    /// <summary>The integrity document's data of a run.</summary>
    /// <param name="ledger">The run's ledger, every round in.</param>
    /// <returns>The data.</returns>
    public static ProofIntegrityData Of(ProofReplayLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var entries = Entries(ledger);
        var answers = ledger.Data.Rounds.SelectMany(round => round.Answers).ToList();
        var causes = new Dictionary<string, int>(StringComparer.Ordinal);
        var failures = new Dictionary<string, int>(StringComparer.Ordinal);
        var repairs = new Dictionary<string, int>(StringComparer.Ordinal);
        var disputes = new List<ProofDisputeData>();
        var compared = 0;
        var agreements = 0;

        foreach (var entry in entries)
        {
            var ruling = entry.Ruling;
            if (ruling.FirstCopies.Count(view => view.IsAnswer) >= ProofReplayRuling.MAJORITY)
            {
                compared++;
                if (ruling.Cause is null)
                    agreements++;
            }

            foreach (var view in ruling.FirstCopies.Concat(ruling.AgainCopies ?? []).Where(view => view.RanAndFailed))
                failures[view.Execution] = failures.GetValueOrDefault(view.Execution) + 1;

            if (ruling.Cause is null)
                continue;

            if (ruling.Cause == ProofRunWords.COPIES_SHORT)
            {
                var reason = ruling.FirstCopies.Select(view => view.Fault).FirstOrDefault(fault => fault.Length > 0) ?? ProofRunRefusals.NO_ANSWER;
                repairs[reason] = repairs.GetValueOrDefault(reason) + 1;
                continue;
            }

            causes[ruling.Cause] = causes.GetValueOrDefault(ruling.Cause) + 1;
            disputes.Add(new ProofDisputeData
            {
                Verification = Word(entry),
                Cause = ruling.Cause,
                Outcome = ruling.Dispute.Length > 0 ? ruling.Dispute : ProofRunWords.TOO_FEW_COPIES,
                Copies = ruling.CopiesCompleted
            });
        }

        return new ProofIntegrityData
        {
            CopiesMade = answers.Count,
            Compared = compared,
            Agreements = agreements,
            Disagreements = compared - agreements,
            DisputeCauses = Counts(causes),
            Lies = Lies(entries),
            WithLies = entries.Count(entry => entry.Ruling.Lies > 0 && !Repeats(entry, entries)),
            ExecutionFailures = Counts(failures),
            RepairsByReason = Counts(repairs),
            Rejected = Sum(ledger.Data.Rounds.SelectMany(round => round.Rejected)),
            NodeFaults = Sum(ledger.Data.Rounds.SelectMany(round => round.Faults)),
            ResultsBound = answers.Count(answer => answer.Bound),
            ResultsUnbound = answers.Count(answer => !answer.Bound),
            PrecheckDisagreements = PrecheckDisagreements(ledger),
            FanOuts = FanOuts(ledger),
            Disputes = disputes
        };
    }

    /// <summary>
    /// The lies of a run: its completed copies against the settled answer, each copy once. The integrity document and
    /// the certificate say this one number.
    /// </summary>
    /// <param name="ledger">The run's ledger, every round in.</param>
    /// <returns>The count.</returns>
    public static int Lies(ProofReplayLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        return Lies(Entries(ledger));
    }

    /// <summary>What a run ran with: the controller, the kernels, the sandbox words its copies used, and the digests of what it was given.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>The data.</returns>
    public static ProofProvenanceData Provenance(ProofReplayLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var inputs = ledger.Data.Inputs;
        var sandboxes = ledger.Data.Rounds.SelectMany(round => round.Answers).Select(Sandbox).Where(word => word.Length > 0).Distinct(StringComparer.Ordinal);
        return new ProofProvenanceData
        {
            Controller = ControllerBuildInfo.VERSION,
            Model = ProofCapabilities.ModelVersion,
            Kernels = Kernels(ledger),
            Sandboxes = [.. ProofResultWords.SANDBOXES.Where(word => sandboxes.Contains(word, StringComparer.Ordinal))],
            Manifest = new ProofDigestData { Sha256 = inputs.ManifestSha256, Bytes = inputs.ManifestBytes },
            Challenge = new ProofDigestData { Sha256 = inputs.Challenge.Sha256, Bytes = inputs.ChallengeBytes },
            Project = new ProofDigestData { Sha256 = inputs.ProjectSha256, Bytes = inputs.ProjectBytes }
        };
    }

    #endregion

    #region Tools

    /// <summary>
    /// The kernels the run's copies ran, by the packages it sent: Lean's by the revision's own checker in the fast stage,
    /// by the comparator in the full one, and nanoda. A run that ended before its kernels ran none.
    /// </summary>
    private static List<ProofKernelData> Kernels(ProofReplayLedger ledger)
    {
        var sent = ledger.Data.Rounds.SelectMany(round => round.Packages).Select(package => package.Verification).ToHashSet(StringComparer.Ordinal);
        var kernels = new List<ProofKernelData>();
        if (sent.Contains(ProofResultWords.FAST))
            kernels.Add(ProofCapabilities.Checker(ledger.Data.Inputs.Manifest.Lean));

        if (sent.Contains(ProofResultWords.COMPARE))
            kernels.Add(ProofCapabilities.Kernel);

        if (sent.Contains(ProofResultWords.KERNEL))
            kernels.Add(ProofCapabilities.Nanoda);

        return kernels;
    }

    /// <summary>Every package of every step with its ruling, the statement check read apart from the export it rode with.</summary>
    private static List<ProofReplayEntry> Entries(ProofReplayLedger ledger)
    {
        return
        [
            .. ProofReplayStep.ALL.SelectMany(step => step.Verifications.SelectMany(verification => ProofReplayRulings.Of(ledger, step, verification))),
            .. ProofReplayRulings.Of(ledger, ProofReplayStep.EXPORT, ProofRunWords.STATEMENT_CHECK)
                .Where(entry => entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []).Any(view => view.IsAnswer || view.RanAndFailed))
        ];
    }

    /// <summary>The copies that lied, each once: a copy whose export lied lied once, though the statement check it rode with differs too.</summary>
    private static int Lies(List<ProofReplayEntry> entries)
    {
        return entries.SelectMany(entry => entry.Ruling.Liars).Select(view => view.Copy).Distinct(ReferenceEqualityComparer.Instance).Count();
    }

    /// <summary>Whether a statement check's lies are all copies its export's entry already counts.</summary>
    private static bool Repeats(ProofReplayEntry entry, List<ProofReplayEntry> entries)
    {
        if (entry.Verification != ProofRunWords.STATEMENT_CHECK)
            return false;

        var counted = entries.Where(other => other.Verification == ProofResultWords.EXPORT_COMPILED && ReferenceEquals(other.Record, entry.Record)).SelectMany(other => other.Ruling.Liars)
            .Select(view => view.Copy).ToHashSet(ReferenceEqualityComparer.Instance);
        return entry.Ruling.Liars.All(view => counted.Contains(view.Copy));
    }

    /// <summary>The verification a dispute is recorded under: the statement check under its export's word, which the documents list.</summary>
    private static string Word(ProofReplayEntry entry)
    {
        return entry.Verification == ProofRunWords.STATEMENT_CHECK ? ProofResultWords.EXPORT_COMPILED : entry.Verification;
    }

    /// <summary>Copies of the full stage whose pre-check differs from the one most of them agree on.</summary>
    private static int PrecheckDisagreements(ProofReplayLedger ledger)
    {
        var prechecks = new[] { ProofResultWords.COMPARE, ProofResultWords.KERNEL }
            .SelectMany(verification => ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, verification))
            .SelectMany(entry => entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []))
            .Select(view => view.Copy.Verification?.Precheck)
            .OfType<ProofExportCheckData>()
            .Select(ProofReplayKeys.Precheck)
            .ToList();
        if (prechecks.Count == 0)
            return 0;

        var most = prechecks.GroupBy(text => text).Max(group => group.Count());
        return prechecks.Count - most;
    }

    /// <summary>Every fan-out that sent something: the first rounds, and of the rounds sent again the repairs and the disputes apart.</summary>
    private static List<ProofFanOutData> FanOuts(ProofReplayLedger ledger)
    {
        var fanOuts = new List<ProofFanOutData>();
        foreach (var round in ledger.Data.Rounds.Where(round => round.Packages.Count > 0))
        {
            (string Word, List<ProofReplayPackageRecordData> Packages)[] parts = round.Copies == ProofReplayStep.FIRST_COPIES
                ? [(ProofRunWords.MAIN, round.Packages)]
                : [(ProofRunWords.REPAIR, [.. round.Packages.Where(package => package.Cause == ProofRunWords.COPIES_SHORT)]),
                   (ProofRunWords.DISPUTE, [.. round.Packages.Where(package => package.Cause != ProofRunWords.COPIES_SHORT)])];

            foreach (var (word, packages) in parts.Where(part => part.Packages.Count > 0))
            {
                var answered = packages.Select(package => round.Answers.Count(answer => answer.Ticket == package.Ticket)).ToList();
                fanOuts.Add(new ProofFanOutData
                {
                    Round = word,
                    Packages = packages.Count,
                    Copies = round.Copies,
                    Selected = packages.Count,
                    Complete = answered.Count(count => count >= round.Copies),
                    Unanswered = answered.Count(count => count == 0)
                });
            }
        }

        return fanOuts;
    }

    private static string Sandbox(ProofReplayCopyData copy)
    {
        return copy.Verification?.Sandbox ?? copy.Modules?.Sandbox ?? copy.Export?.Sandbox ?? copy.Challenge?.Sandbox ?? "";
    }

    private static List<ProofCountData> Counts(Dictionary<string, int> counts)
    {
        return [.. counts.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => ProofCountData.Of(pair.Key, pair.Value))];
    }

    private static List<ProofCountData> Sum(IEnumerable<ProofCountData> counts)
    {
        return [.. counts.GroupBy(count => count.Name).OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => ProofCountData.Of(group.Key, group.Sum(count => count.Count)))];
    }

    #endregion
}
