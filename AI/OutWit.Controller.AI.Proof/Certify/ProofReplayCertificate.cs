using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The run's data of a <c>replay</c>'s certificate, before its settled state settles it: what only the run knows (the
/// claim, the inputs, the versions, each verification's program, ending, time, peak, caps and sandboxes, the reader's
/// recipe). Every word the settlement decides, every count of copies and machines and every member the contract leaves
/// out for the state is the model's to set (<see cref="ProofCertificateDocument.Settle"/>), never this one's. The lies
/// are the one count the settled state does not hold: they are the run's, the number the integrity document states
/// (<see cref="ProofReplayIntegrity.Lies"/>), and the model keeps them as they are given.
/// </summary>
internal static class ProofReplayCertificate
{
    #region Functions

    /// <summary>The run's data of the certificate.</summary>
    /// <param name="ledger">The run's ledger, every round in.</param>
    /// <param name="state">The settled state of its steps.</param>
    /// <returns>The data.</returns>
    public static ProofCertificateData Data(ProofReplayLedger ledger, ProofCertificateStateData state)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(state);

        var inputs = ledger.Data.Inputs;
        var challenge = ProofReplaySettled.Challenge(ledger);
        var compare = Entry(ledger, ProofResultWords.COMPARE);
        var kernel = Entry(ledger, ProofResultWords.KERNEL);
        var profile = ledger.Pinned ? ProofRunProvenance.Profile : ledger.Data.ProfileData;
        var export = Export(ledger, state);
        var used = Used(state);

        return new ProofCertificateData
        {
            Refusal = Refusal(ledger, state),
            Claim = new ProofCertificateClaimData
            {
                // The copies audit the axioms of the whole export, not of each theorem: no theorem's own list is claimed.
                Theorems = [.. inputs.Manifest.Theorems.Select(name => new ProofTheoremData { Name = name, Axioms = null })],
                Challenge = new ProofCertificateChallengeData
                {
                    Source = inputs.Challenge.Source,
                    Catalogue = inputs.Challenge.Catalogue?.Clone(),
                    Modules = [.. inputs.Challenge.Modules.Select(module => module.Clone())],
                    Options = [.. inputs.Challenge.Options.Select(option => option.Clone())],
                    ThreadStackKb = inputs.Challenge.ThreadStackKb,
                    Sha256 = inputs.Challenge.Sha256,
                    ExportSha256 = challenge?.Export?.Sha256,
                    ExportBytes = challenge?.Export?.Bytes
                },
                PermittedAxioms = [.. inputs.Options.PermittedAxioms],
                AllowNative = inputs.Options.AllowNative
            },
            Dimensions = new ProofCertificateDimensionsData
            {
                StatementIntegrity = new ProofCertificateStatementData { MatcherVersion = ProofProfilePins.LEAN_VERSION },
                AxiomIntegrity = new ProofCertificateAxiomsData { Native = used.Count(ProofAxioms.IsNative) },
                KernelVerification = new ProofCertificateKernelsData
                {
                    Kernels =
                    [
                        new ProofCertificateKernelData { Name = ProofDocumentWords.KERNEL_LEAN, Version = ProofProfilePins.LEAN_VERSION, Verification = ProofResultWords.COMPARE },
                        new ProofCertificateKernelData { Name = ProofDocumentWords.KERNEL_NANODA, Version = ProofKernelRun.VERSION, Verification = ProofResultWords.KERNEL }
                    ]
                },
                ExecutionIntegrity = new ProofCertificateExecutionData { Lies = ProofReplayIntegrity.Lies(ledger) },
                SourceProvenance = new ProofCertificateSourceData { Project = inputs.Manifest.Project.Clone(), SourcesSha256 = inputs.Manifest.Sources?.Sha256 }
            },
            Inputs = new ProofCertificateInputsData
            {
                Form = inputs.Manifest.Form,
                ManifestSha256 = inputs.ManifestSha256,
                Export = export,
                Compiled = inputs.Manifest.Compiled is { } compiled
                    ? new ProofCertificateCompiledData { BlobSha256 = compiled.BlobSha256, BlobBytes = compiled.BlobBytes, Modules = compiled.Modules.Count }
                    : null
            },
            Versions = new ProofCertificateVersionsData
            {
                Lean = $"{inputs.Manifest.Lean} ({inputs.Manifest.LeanGithash})",
                Mathlib = inputs.Manifest.Mathlib,
                Profile = profile is null ? null : new ProofCertificateProfileData
                {
                    Id = profile.Id,
                    ManifestSha256 = profile.Environment.ManifestSha256,
                    MachinesAgreed = ledger.Pinned ? 0 : state.Profile?.MachinesAgreed ?? 0,
                    ReproducedFromSource = profile.ReproducedFromSource
                },
                Toolchain = new ProofCertificateToolchainData { Lean = ProofProfilePins.LEAN_VERSION, Archives = [.. ProofRunProvenance.Profile.Lean.Archives.Select(archive => archive.Clone())] },
                Controller = ControllerBuildInfo.VERSION,
                Model = ProofCapabilities.ModelVersion
            },
            Stages = new ProofCertificateStagesData
            {
                Fast = Fast(ledger),
                Full = new ProofCertificateFullData
                {
                    Verifications = [.. new[] { compare, kernel }.OfType<ProofReplayEntry>().Select(Verification)],
                    Declarations = export?.Precheck?.Constants
                }
            },
            Recheck = ProofReplayRecipe.Of(ledger, profile, challenge?.Export?.Sha256, export?.Sha256 ?? "", compare?.Record.Caps, kernel?.Record.Caps)
        };
    }

    /// <summary>Every copy of the fast stage, <c>compare</c> and <c>kernel</c>, as the report and the integrity document list them, in the ledger's order.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>The copies; one a node did not work on ended <c>unavailable</c>.</returns>
    public static List<ProofVerificationResultData> Copies(ProofReplayLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var copies = new List<ProofVerificationResultData>();
        foreach (var step in new[] { ProofReplayStep.MODULES, ProofReplayStep.FULL })
        {
            foreach (var again in new[] { false, true })
            {
                var round = ledger.Round(step, again);
                foreach (var copy in round?.Answers ?? [])
                    copies.Add(Listed(copy, round!.Packages.Find(package => package.Ticket == copy.Ticket)?.Verification ?? step.Verifications[0]));
            }
        }

        return copies;
    }

    #endregion

    #region Tools

    private static ProofReplayEntry? Entry(ProofReplayLedger ledger, string verification)
    {
        return ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, verification).FirstOrDefault();
    }

    /// <summary>The axioms of the deciding audit: compare's, or the statement check's when it decides.</summary>
    private static List<string> Used(ProofCertificateStateData state)
    {
        var check = state.Form == ProofRunWords.COMPILED ? state.StatementCheck : null;
        var decides = check is { Execution: ProofResultWords.COMPLETED, Refusal.Length: 0 } && (check.Outcome != ProofResultWords.ACCEPTED || state.Stages == ProofRunWords.FAST);
        return (decides ? check!.Axioms : state.Compare?.Axioms) ?? [];
    }

    /// <summary>The refusal the run's state decides, with the words of the copy that settled it.</summary>
    private static ProofCertificateRefusalData? Refusal(ProofReplayLedger ledger, ProofCertificateStateData state)
    {
        var settlement = ProofCertificateSettlement.Settle(state);
        if (settlement.RefusalCode.Length == 0)
            return null;

        var message = settlement.RefusalCode switch
        {
            ProofRunRefusals.CAP_OVER_CEILING => "A cap computed from the verified sizes of the exports passes the ceilings of 24 GiB of memory and 8 hours.",
            ProofRunRefusals.PROFILE_UNAVAILABLE when Lacking(ledger) is { } lack => "No machine could make the revision's profile: " + lack + ".",
            ProofRunRefusals.PROFILE_UNAVAILABLE => "Mathlib's cache lacks the revision, or two machines did not agree on its manifest.",
            ProofRunRefusals.CHALLENGE_MISMATCH => "The machines that exported the challenge made exports of different bytes, and three more did not settle it.",
            ProofRunRefusals.CHALLENGE_ERROR => ProofReplaySettled.Settled(ledger, ProofReplayStep.CHALLENGE, ProofResultWords.CHALLENGE_EXPORT)?.Copy.Challenge?.Message ?? "",
            ProofRunRefusals.LOAD_ERROR or ProofRunRefusals.COMPILED_INVALID => ProofReplaySettled.Settled(ledger, ProofReplayStep.EXPORT, ProofResultWords.EXPORT_COMPILED)?.Copy.Export?.Message
                                           ?? ProofReplayRulings.Of(ledger, ProofReplayStep.MODULES, ProofResultWords.FAST).Select(entry => entry.Ruling.Settled?.Copy.Modules?.Message)
                                               .FirstOrDefault(text => !string.IsNullOrEmpty(text)) ?? "",
            _ => Entry(ledger, ProofResultWords.COMPARE)?.Ruling.Settled?.Copy.Verification?.Ending?.Message
                 ?? ProofReplaySettled.Settled(ledger, ProofReplayStep.EXPORT, ProofResultWords.EXPORT_COMPILED)?.Copy.Export?.Message ?? ""
        };

        return new ProofCertificateRefusalData { Code = settlement.RefusalCode, Where = settlement.RefusalWhere, Message = ProofDocumentText.Cut(message) };
    }

    /// <summary>
    /// What the machines that were to make the revision's profile said they lack, when every one of them lacked something
    /// of its own (a folder that is not too deep, a git): nothing is known of the revision then. Null otherwise.
    /// </summary>
    private static string? Lacking(ProofReplayLedger ledger)
    {
        var said = ProofReplayRulings.Of(ledger, ProofReplayStep.PROFILE, ProofResultWords.PROFILE)
            .SelectMany(entry => entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []))
            .Select(view => view.Message == ProofNodeFaults.DEEP_JOB ? ProofNodeFaults.DEEP : view.Message)
            .ToHashSet(StringComparer.Ordinal);
        return said.Count > 0 && said.All(ProofNodeFaults.CANNOT_MAKE.Contains) ? string.Join("; ", ProofNodeFaults.CANNOT_MAKE.Where(said.Contains)) : null;
    }

    /// <summary>The export the full stage read: the manifest's (export form) or the one machines made from the files.</summary>
    private static ProofCertificateExportData? Export(ProofReplayLedger ledger, ProofCertificateStateData state)
    {
        var inputs = ledger.Data.Inputs;
        var precheck = Precheck(ledger);
        if (inputs.Manifest.Export is { } stated)
        {
            return new ProofCertificateExportData
            {
                BlobSha256 = stated.BlobSha256,
                BlobBytes = stated.BlobBytes,
                Compression = stated.Compression,
                Sha256 = stated.Sha256,
                Bytes = stated.Bytes,
                Verified = state.Precheck is { Execution: ProofResultWords.COMPLETED, Refusal.Length: 0, Outcome: ProofResultWords.ACCEPTED } ? true : null,
                Meta = inputs.Meta?.Clone(),
                Precheck = precheck
            };
        }

        var made = ProofReplaySettled.Export(ledger);
        if (made?.Export is not { } export)
            return null;

        return new ProofCertificateExportData
        {
            BlobSha256 = export.BlobSha256,
            BlobBytes = export.BlobBytes,
            Compression = ProofRunWords.ZSTD,
            Sha256 = export.Sha256,
            Bytes = export.Bytes,
            Verified = state.Precheck is { Execution: ProofResultWords.COMPLETED, Refusal.Length: 0, Outcome: ProofResultWords.ACCEPTED } ? true : null,
            Precheck = precheck ?? made.Precheck?.Clone(),
            StatementCheck = StatementCheck(ledger, state)
        };
    }

    /// <summary>The pre-check of the full stage's copies that settled; null when none did.</summary>
    private static ProofExportCheckData? Precheck(ProofReplayLedger ledger)
    {
        var settled = new[] { Entry(ledger, ProofResultWords.COMPARE), Entry(ledger, ProofResultWords.KERNEL) }
            .Select(entry => entry?.Ruling.Settled?.Copy.Verification?.Precheck)
            .FirstOrDefault(precheck => precheck is not null);
        if (settled is not null)
            return settled.Clone();

        // No verification settled: the pre-check the copies that reached it agreed on, whatever came after it.
        var copies = ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, ProofResultWords.COMPARE).Concat(ProofReplayRulings.Of(ledger, ProofReplayStep.FULL, ProofResultWords.KERNEL))
            .SelectMany(entry => entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []))
            .Select(view => view.Copy.Verification?.Precheck)
            .OfType<ProofExportCheckData>()
            .ToList();
        return copies.Count > 0 && copies.All(copy => ProofReplayKeys.Precheck(copy) == ProofReplayKeys.Precheck(copies[0])) ? copies[0].Clone() : null;
    }

    /// <summary>The compiled form's statement check as its copies settled it.</summary>
    private static ProofCertificateStatementCheckData? StatementCheck(ProofReplayLedger ledger, ProofCertificateStateData state)
    {
        var entry = ProofReplayRulings.Of(ledger, ProofReplayStep.EXPORT, ProofRunWords.STATEMENT_CHECK).FirstOrDefault();
        if (entry is null || state.StatementCheck is not { } step)
            return null;

        var views = entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []).ToList();
        var settled = entry.Ruling.Settled?.Copy.Export;
        var checks = views.Select(view => view.Copy.Export?.Steps.Find(part => part.Step == ProofCompiledWords.STEP_CHECK)).OfType<ProofCompiledStepData>().ToList();
        var completed = views.Where(view => view.IsAnswer).Select(view => view.Copy.Export?.Steps.Find(part => part.Step == ProofCompiledWords.STEP_CHECK)?.Seconds).OfType<double>().ToList();
        return new ProofCertificateStatementCheckData
        {
            Outcome = settled?.CheckOutcome,
            Message = settled?.CheckOutcome == ProofRunWords.PASSED ? null : settled?.CheckMessage,
            Function = ProofDocumentWords.CHECK_FUNCTION,
            Version = ProofProfilePins.LEAN_VERSION,
            Kernel = ProofRunWords.NOT_RUN,
            AxiomsUsed = settled?.CheckOutcome == ProofRunWords.PASSED ? ProofAxioms.Canonical(settled.AxiomsUsed ?? []) : null,
            CopiesAsked = step.CopiesAsked,
            CopiesCompleted = step.CopiesCompleted,
            MachinesAgreed = step.MachinesAgreed,
            SettledBy = step.SettledBy,
            Seconds = settled is null || completed.Count == 0 ? null : Math.Round(completed.Max(), 3),
            PeakBytes = settled is null || checks.Count == 0 ? null : checks.Max(part => part.PeakBytes)
        };
    }

    /// <summary>The fast stage's data: the modules replayed and the slowest copy.</summary>
    private static ProofCertificateFastData Fast(ProofReplayLedger ledger)
    {
        var batches = ProofReplayRulings.Of(ledger, ProofReplayStep.MODULES, ProofResultWords.FAST);
        var completed = batches.SelectMany(entry => entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? [])).Where(view => view.IsAnswer).Select(view => view.Copy.Modules!.Seconds).OfType<double>().ToList();
        return new ProofCertificateFastData
        {
            Modules = batches.Where(entry => entry.Ruling.Settled is not null).Sum(entry => entry.Record.Batch.Count),
            Seconds = completed.Count == 0 ? null : Math.Round(completed.Max(), 3)
        };
    }

    /// <summary>One verification of the full stage: its program, its settled copy's ending, the slowest completed copy, the largest peak, the caps and the sandboxes.</summary>
    private static ProofCertificateVerificationData Verification(ProofReplayEntry entry)
    {
        var compare = entry.Verification == ProofResultWords.COMPARE;
        var views = entry.Ruling.FirstCopies.Concat(entry.Ruling.AgainCopies ?? []).ToList();
        var results = views.Select(view => view.Copy.Verification).OfType<ProofVerificationResultData>().Where(result => result.FaultCode.Length == 0).ToList();
        var ended = entry.Ruling.Settled?.Copy.Verification?.Ending ?? views.Where(view => view.RanAndFailed).Select(view => view.Copy.Verification?.Ending).FirstOrDefault(ending => ending is not null);
        var completed = views.Where(view => view.IsAnswer).Select(view => view.Copy.Verification!.Seconds).OfType<double>().ToList();
        var peaks = results.Select(result => result.PeakBytes).OfType<long>().ToList();
        return new ProofCertificateVerificationData
        {
            Verification = entry.Verification,
            Program = compare ? ProofDocumentWords.PROGRAM_COMPARATOR : ProofDocumentWords.PROGRAM_NANODA,
            Kernel = compare ? ProofDocumentWords.KERNEL_LEAN : ProofDocumentWords.KERNEL_NANODA,
            Version = compare ? ProofProfilePins.LEAN_VERSION : ProofKernelRun.VERSION,
            Ending = ended?.Clone(),
            Seconds = completed.Count == 0 ? null : Math.Round(completed.Max(), 3),
            PeakBytes = peaks.Count == 0 ? null : peaks.Max(),
            Caps = entry.Record.Caps?.Clone(),
            Sandboxes = [.. results.Where(result => result.Sandbox.Length > 0).GroupBy(result => result.Sandbox).OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => ProofCountData.Of(group.Key, group.Count()))]
        };
    }

    /// <summary>A copy as the report lists it: its verification's result, a fast stage's in the same form; one no program ran for ended <c>unavailable</c>.</summary>
    private static ProofVerificationResultData Listed(ProofReplayCopyData copy, string verification)
    {
        // A copy that ran nothing (the node's fault) ran in no sandbox; neither did one whose node named none.
        if (copy.Verification is { } result)
        {
            if (result.FaultCode.Length > 0)
                return new ProofVerificationResultData { Verification = verification, Execution = ProofResultWords.UNAVAILABLE, Outcome = ProofResultWords.UNDETERMINED, Sandbox = ProofResultWords.NONE };

            if (result.Sandbox.Length > 0)
                return result;

            var listed = result.Clone();
            listed.Sandbox = ProofResultWords.NONE;
            return listed;
        }

        var replayed = copy.Modules!;
        return new ProofVerificationResultData
        {
            Verification = ProofResultWords.FAST,
            Execution = replayed.FaultCode.Length > 0 ? ProofResultWords.UNAVAILABLE : replayed.Execution,
            Outcome = replayed.FaultCode.Length > 0 || replayed.Execution != ProofResultWords.COMPLETED ? ProofResultWords.UNDETERMINED : replayed.Outcome,
            Refusal = replayed.Refusal,
            Modules = replayed.Modules,
            Seconds = replayed.Seconds,
            PeakBytes = replayed.PeakBytes,
            Caps = replayed.Caps?.Clone(),
            Sandbox = replayed.Sandbox.Length == 0 ? ProofResultWords.NONE : replayed.Sandbox
        };
    }

    #endregion
}
