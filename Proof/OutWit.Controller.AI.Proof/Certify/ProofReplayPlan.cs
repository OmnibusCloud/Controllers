using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The packages of a round of a <c>replay</c>, planned once from the ledger. The first round of a step sends what the
/// job needs and what the steps before it settled allows: the revision's profile when it is not the <c>check</c>
/// profile's; the challenge's export on the profile; the compiled form's export; the fast stage's batches across the
/// group's width (<see cref="ProofReplayBatches"/>), when the statement check did not refuse; the full stage's two
/// verifications, when the statement check did not refuse and their caps are within the ceilings. The round sent again
/// holds the packages of the first whose answers were short or differed, each under a ticket of its own. A package a
/// step cannot have is not made: its fan-out is empty, and the certificate says what did not settle.
/// </summary>
internal static class ProofReplayPlan
{
    #region Functions

    /// <summary>
    /// Plans a round from the ledger; the ledger is left as it is, and takes the round in with the packages the script
    /// sent (<see cref="Round"/>).
    /// </summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="step">The step.</param>
    /// <param name="again">Whether it is the round sent again.</param>
    /// <param name="machines">How many machines can take a batch of the fast stage; null when the host cannot say.</param>
    /// <returns>The packages, of the step's type, in the plan's order, and the refusal of the host's own that kept them from being sent (the caps), or empty.</returns>
    /// <exception cref="InvalidOperationException">The round is not the run's next.</exception>
    public static (List<object> Packages, string Refusal) Run(ProofReplayLedger ledger, ProofReplayStep step, bool again, int? machines)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(step);

        ledger.EnsureNext(step, again);
        var round = Empty(step, again);
        var packages = again ? Again(ledger, step, round) : First(ledger, step, round, machines);
        return (packages, round.Refusal);
    }

    /// <summary>
    /// The round the script sent, as the ledger keeps it: every package it sent held to what a plan of this run makes of
    /// the ledger (the step's verifications, tickets of their form and each once, the fast stage's batches a run of the
    /// manifest's modules covering each once, a package sent again only when it is short or differs, and none left out),
    /// each recorded with its key, its batch, its caps and the digests a copy must name; the caps' refusal when nothing was
    /// to be sent.
    /// </summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="step">The step.</param>
    /// <param name="again">Whether it is the round sent again.</param>
    /// <param name="sent">The packages the script sent.</param>
    /// <returns>The round, not taken in yet.</returns>
    /// <exception cref="InvalidOperationException">The round is not the run's next, or a package is not one its plan makes.</exception>
    public static ProofReplayRoundData Round(ProofReplayLedger ledger, ProofReplayStep step, bool again, IReadOnlyList<object?> sent)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(sent);

        ledger.EnsureNext(step, again);
        var round = Empty(step, again);
        // What the plan makes of the ledger, and whether the host refused it. The batches of the modules are the width's, which is another by now: they are held to the manifest below.
        var planned = (again ? Again(ledger, step, round) : First(ledger, step, round, machines: null)).Count;
        round.Packages = [];
        var isBatches = step == ProofReplayStep.MODULES && !again;
        if (isBatches ? (sent.Count == 0) != (planned == 0) : sent.Count != planned)
            throw new InvalidOperationException($"The script sent {sent.Count} package(s) for '{round.Word}' where its plan makes {planned}: what the plan made did not reach the script's fan-out.");

        if (sent.Count == 0)
            return round;

        var first = again ? ledger.Round(step, again: false)! : null;
        var place = 0;
        foreach (var package in sent)
        {
            var verification = VerificationOf(package);
            if (verification is null || !step.Verifications.Contains(verification) || !ProofTickets.IsWellFormed(ProofReplayBindings.TicketOfPackage(package))
                || round.Packages.Any(known => known.Ticket == ProofReplayBindings.TicketOfPackage(package)))
                throw new InvalidOperationException($"A package the script sent for '{round.Word}' is not one this round plans: it asks for another verification, or has no ticket of its own.");

            Record(round, package!, verification, step == ProofReplayStep.MODULES && !again ? place++ : -1);
            if (again)
            {
                var record = round.Packages[^1];
                var origin = first!.Packages.Find(known => known.Verification == record.Verification && known.Batch.SequenceEqual(record.Batch));
                var cause = origin is null ? null : Verifications(origin.Verification).Select(word => Cause(ledger, step, word, origin.Key)).FirstOrDefault(found => found is not null);
                // Each package of the first round goes out once more at most: none sent before this one stands for it.
                if (origin is null || cause is null || round.Packages.Take(round.Packages.Count - 1).Any(known => known.Key == origin.Key))
                    throw new InvalidOperationException($"A package the script sent for '{round.Word}' was not short of answers, nor did its answers differ.");

                record.Key = origin.Key;
                record.Cause = cause;
            }
        }

        if (isBatches && !round.Packages.SelectMany(package => package.Batch).SequenceEqual(Enumerable.Range(0, ledger.Data.Inputs.Manifest.Compiled?.Modules.Count ?? 0)))
            throw new InvalidOperationException("The batches the script sent do not hold every module of the manifest once, in its order.");

        return round;
    }

    #endregion

    #region Tools

    private static ProofReplayRoundData Empty(ProofReplayStep step, bool again)
    {
        return new ProofReplayRoundData
        {
            Word = ProofReplayStep.ROUNDS[step.Round(again)],
            Copies = again ? ProofReplayStep.AGAIN_COPIES : ProofReplayStep.FIRST_COPIES
        };
    }

    private static string? VerificationOf(object? package)
    {
        return package switch
        {
            ProofProfileRequestData => ProofResultWords.PROFILE,
            ProofChallengePackageData => ProofResultWords.CHALLENGE_EXPORT,
            ProofCompiledPackageData compiled => compiled.Verification,
            ProofVerificationPackageData full => full.Verification,
            _ => null
        };
    }

    private static List<object> First(ProofReplayLedger ledger, ProofReplayStep step, ProofReplayRoundData round, int? machines)
    {
        var inputs = ledger.Data.Inputs;
        var form = inputs.Manifest.Form;
        var stages = inputs.Options.Stages;
        if (step == ProofReplayStep.PROFILE)
            return ledger.Pinned ? [] : [Record(round, Profile(ledger), ProofResultWords.PROFILE)];

        // Every step after the profile needs it: pinned, or settled by two machines.
        if (!ledger.Pinned && ledger.Data.Profile is null)
            return [];

        if (step == ProofReplayStep.CHALLENGE)
            return [Record(round, Challenge(ledger), ProofResultWords.CHALLENGE_EXPORT)];

        var challenge = ProofReplaySettled.Challenge(ledger);
        if (challenge is null)
            return [];

        if (form == ProofRunWords.COMPILED && step == ProofReplayStep.EXPORT)
            return [Record(round, Compiled(ledger, ProofResultWords.EXPORT_COMPILED, challenge.Export, []), ProofResultWords.EXPORT_COMPILED)];

        if (step == ProofReplayStep.EXPORT)
            return [];

        // The compiled form's later steps need its export, and end at the statement check's refusal.
        var export = ProofReplaySettled.Export(ledger);
        if (form == ProofRunWords.COMPILED && (export is null || ProofReplaySettled.CheckRefused(ledger)))
            return [];

        if (step == ProofReplayStep.MODULES)
        {
            if (form != ProofRunWords.COMPILED || stages == ProofStages.Full)
                return [];

            var batches = ProofReplayBatches.Of(inputs.Manifest.Compiled!.Modules.Count, machines);
            return [.. batches.Select((batch, place) => Record(round, Compiled(ledger, ProofResultWords.FAST, null, batch), ProofResultWords.FAST, place))];
        }

        return stages == ProofStages.Fast ? [] : Full(ledger, round, challenge, export);
    }

    private static List<object> Again(ProofReplayLedger ledger, ProofReplayStep step, ProofReplayRoundData round)
    {
        var first = ledger.Round(step, again: false)!;
        var packages = new List<object>();
        foreach (var record in first.Packages)
        {
            // A package goes out again when a verification it answers for is short or differs.
            var cause = Verifications(record.Verification).Select(verification => Cause(ledger, step, verification, record.Key)).FirstOrDefault(cause => cause is not null);
            if (cause is null)
                continue;

            var package = Repeat(ledger, record);
            if (package is null)
                continue;

            packages.Add(Record(round, package, record.Verification));
            round.Packages[^1].Key = record.Key;
            round.Packages[^1].Cause = cause;
        }

        return packages;
    }

    private static string? Cause(ProofReplayLedger ledger, ProofReplayStep step, string verification, string key)
    {
        return ProofReplayRulings.Of(ledger, step, verification).Find(entry => entry.Record.Key == key)?.Ruling.Cause;
    }

    private static IEnumerable<string> Verifications(string verification)
    {
        return verification == ProofResultWords.EXPORT_COMPILED ? [ProofResultWords.EXPORT_COMPILED, ProofRunWords.STATEMENT_CHECK] : [verification];
    }

    /// <summary>The package of the first round once more, under a ticket of its own; the original is rebuilt from the ledger.</summary>
    private static object? Repeat(ProofReplayLedger ledger, ProofReplayPackageRecordData record)
    {
        var challenge = ProofReplaySettled.Challenge(ledger);
        return record.Verification switch
        {
            ProofResultWords.PROFILE => Profile(ledger),
            ProofResultWords.CHALLENGE_EXPORT => Challenge(ledger),
            ProofResultWords.EXPORT_COMPILED => challenge is null ? null : Compiled(ledger, ProofResultWords.EXPORT_COMPILED, challenge.Export, []),
            ProofResultWords.FAST => Compiled(ledger, ProofResultWords.FAST, null, record.Batch),
            _ => challenge is null ? null : Verification(ledger, record.Verification, challenge, ProofReplaySettled.Export(ledger), record.Caps!)
        };
    }

    private static List<object> Full(ProofReplayLedger ledger, ProofReplayRoundData round, ProofChallengeExportData challenge, ProofCompiledExportData? export)
    {
        var options = ledger.Data.Inputs.Options;
        var exportBytes = export?.Export?.Bytes ?? ledger.Data.Inputs.Manifest.Export!.Bytes;
        var caps = new[] { ProofResultWords.COMPARE, ProofResultWords.KERNEL }.Select(word => (Word: word, Caps: ProofReplayCapsPlan.Full(word, exportBytes, challenge.Export!.Bytes, options))).ToList();

        // A cap past the ceilings is a refusal before anything is sent, never cut down.
        if (caps.Any(cap => !ProofReplayCaps.InRange(cap.Caps)))
        {
            round.Refusal = ProofRunRefusals.CAP_OVER_CEILING;
            return [];
        }

        return [.. caps.Select(cap => Record(round, Verification(ledger, cap.Word, challenge, export, cap.Caps), cap.Word))];
    }

    private static object Record(ProofReplayRoundData round, object package, string verification, int batch = -1)
    {
        var (ticket, caps) = package switch
        {
            ProofProfileRequestData request => (request.Ticket, (ProofCapsData?)null),
            ProofChallengePackageData challenge => (challenge.Ticket, challenge.Caps),
            ProofCompiledPackageData compiled => (compiled.Ticket, compiled.Caps),
            ProofVerificationPackageData full => (full.Ticket, full.Caps),
            _ => throw new ArgumentException("A package of a replay's step is a profile's request, a challenge, a compiled form's or a verification's.", nameof(package))
        };

        round.Packages.Add(new ProofReplayPackageRecordData
        {
            Ticket = ticket,
            Verification = verification,
            Key = batch < 0 ? verification : $"{verification} {batch}",
            Batch = package is ProofCompiledPackageData { Batch: { } modules } ? [.. modules] : [],
            Caps = caps?.Clone(),
            Digests = package switch
            {
                ProofVerificationPackageData full => $"{full.ExportSha256} {full.ChallengeExportSha256}",
                ProofCompiledPackageData { Challenge: { } challenge } => challenge.Sha256,
                _ => ""
            }
        });
        return package;
    }

    private static ProofProfileRequestData Profile(ProofReplayLedger ledger)
    {
        var manifest = ledger.Data.Inputs.Manifest;
        return new ProofProfileRequestData
        {
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Lean = manifest.Lean,
            LeanGithash = manifest.LeanGithash,
            Mathlib = manifest.Mathlib
        };
    }

    private static ProofChallengePackageData Challenge(ProofReplayLedger ledger)
    {
        var inputs = ledger.Data.Inputs;
        return new ProofChallengePackageData
        {
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Profile = ledger.Data.Profile?.Reference.Clone(),
            Lean = inputs.Manifest.Lean,
            LeanGithash = inputs.Manifest.LeanGithash,
            Mathlib = inputs.Manifest.Mathlib,
            Modules = [.. inputs.Challenge.Modules.Select(module => module.Clone())],
            Options = [.. inputs.Challenge.Options.Select(option => option.Clone())],
            ThreadStackKb = inputs.Challenge.ThreadStackKb,
            Theorems = [.. inputs.Manifest.Theorems],
            PermittedAxioms = [.. inputs.Options.PermittedAxioms],
            AllowNative = inputs.Options.AllowNative,
            Caps = ProofReplayCapsPlan.Own(inputs.Options)
        };
    }

    private static ProofCompiledPackageData Compiled(ProofReplayLedger ledger, string verification, ProofExportBlobData? challenge, List<int> batch)
    {
        var inputs = ledger.Data.Inputs;
        var compiled = inputs.Manifest.Compiled!;
        return new ProofCompiledPackageData
        {
            Verification = verification,
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Profile = ledger.Data.Profile?.Reference.Clone(),
            Lean = inputs.Manifest.Lean,
            LeanGithash = inputs.Manifest.LeanGithash,
            Mathlib = inputs.Manifest.Mathlib,
            ArchiveBlobId = inputs.ProjectBlobId,
            ArchiveSha256 = inputs.ProjectSha256,
            ArchiveBytes = inputs.ProjectBytes,
            ModulesBlobId = inputs.Modules!.BlobId,
            ModulesSha256 = inputs.Modules.BlobSha256,
            ModulesBytes = inputs.Modules.BlobBytes,
            ModuleCount = compiled.Modules.Count,
            SolutionModule = compiled.SolutionModule!,
            Theorems = [.. inputs.Manifest.Theorems],
            PermittedAxioms = [.. inputs.Options.PermittedAxioms],
            AllowNative = inputs.Options.AllowNative,
            Challenge = challenge?.Clone(),
            Batch = [.. batch],
            Caps = ProofReplayCapsPlan.Own(inputs.Options)
        };
    }

    private static ProofVerificationPackageData Verification(ProofReplayLedger ledger, string verification, ProofChallengeExportData challenge, ProofCompiledExportData? export,
        ProofCapsData caps)
    {
        var inputs = ledger.Data.Inputs;
        var stated = inputs.Manifest.Export;
        var made = export?.Export;
        return new ProofVerificationPackageData
        {
            Verification = verification,
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            ExportBlobId = made?.BlobId ?? inputs.ProjectBlobId,
            ExportBlobSha256 = made?.BlobSha256 ?? inputs.ProjectSha256,
            ExportBlobBytes = made?.BlobBytes ?? inputs.ProjectBytes,
            ExportCompression = made is null ? stated!.Compression : ProofRunWords.ZSTD,
            ExportSha256 = made?.Sha256 ?? stated!.Sha256,
            ExportBytes = made?.Bytes ?? stated!.Bytes,
            ChallengeExportBlobId = challenge.Export!.BlobId,
            ChallengeExportSha256 = challenge.Export.Sha256,
            ChallengeExportBytes = challenge.Export.Bytes,
            Lean = inputs.Manifest.Lean,
            LeanGithash = inputs.Manifest.LeanGithash,
            Theorems = [.. inputs.Manifest.Theorems],
            Caps = caps.Clone(),
            PermittedAxioms = [.. inputs.Options.PermittedAxioms],
            AllowNative = inputs.Options.AllowNative
        };
    }

    #endregion
}
