using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The intake of a round of a <c>replay</c>: what came back is read once and held to what was asked. A result of
/// another kind, for no package of the round, for another package than the platform says, given twice, or with other
/// input digests than its package's is refused and counted by word; a copy the node did not work on is its fault,
/// counted by code and no answer; a copy that brought nothing back is lost. More answers to a package than it was asked
/// for are kept and marked: the package is then settled as a dispute. A fast stage's answer comes with its modules' rows,
/// read from their blob and held to the batch. An answer that is not of the form a node gives it
/// (<see cref="ProofReplayAnswerRules"/>) is refused before anything of it is read. Once the revision's profile settles, its <c>proof-profile/1</c> is
/// written as a blob and every later package names the profile by it.
/// </summary>
internal static class ProofReplayTake
{
    #region Functions

    /// <summary>
    /// Takes a round in.
    /// </summary>
    /// <param name="ledger">The run's ledger; the round's answers are added to it.</param>
    /// <param name="step">The step.</param>
    /// <param name="again">Whether it is the round sent again.</param>
    /// <param name="sent">The packages the script sent: the round's, in the plan's order.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>A task that ends when the round is in.</returns>
    /// <exception cref="InvalidOperationException">The round is not the run's next, or the script sent packages its plan does not make.</exception>
    public static async Task RunAsync(ProofReplayLedger ledger, ProofReplayStep step, bool again, IReadOnlyList<object?> sent, IReadOnlyList<object?> returned, ProofHostCall call)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(sent);
        ArgumentNullException.ThrowIfNull(returned);

        var round = ProofReplayPlan.Round(ledger, step, again, sent);
        ledger.Data.Rounds.Add(round);

        var rejected = new Dictionary<string, int>(StringComparer.Ordinal);
        var faults = new Dictionary<string, int>(StringComparer.Ordinal);
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var answers = new List<ProofReplayCopyData>();
        foreach (var result in returned)
        {
            call.Cancellation.ThrowIfCancellationRequested();
            if (result is null)
            {
                round.Lost++;
                continue;
            }

            var (copy, refusal, fault) = await ReadAsync(round, result, seen, call).ConfigureAwait(false);
            if (refusal is not null)
                rejected[refusal] = rejected.GetValueOrDefault(refusal) + 1;

            if (fault is not null)
                faults[fault] = faults.GetValueOrDefault(fault) + 1;

            if (copy is not null)
                answers.Add(copy);
        }

        // More answers than a package was asked for: which of them is the machine's own cannot be told.
        foreach (var group in answers.GroupBy(answer => answer.Ticket).Where(group => group.Count() > round.Copies))
        {
            foreach (var answer in group)
                answer.Surplus = true;
        }

        round.Answers = [.. answers.OrderBy(answer => Order(step, answer), StringComparer.Ordinal)];
        round.Rejected = [.. rejected.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => ProofCountData.Of(pair.Key, pair.Value))];
        round.Faults = [.. faults.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => ProofCountData.Of(pair.Key, pair.Value))];
        round.Taken = true;

        if (step == ProofReplayStep.PROFILE && ledger.Data.Profile is null)
            await SettleProfileAsync(ledger, call).ConfigureAwait(false);
    }

    #endregion

    #region Tools

    /// <summary>One result read: the copy kept, or why it is refused, or the node's fault.</summary>
    private static async Task<(ProofReplayCopyData? Copy, string? Refusal, string? Fault)> ReadAsync(ProofReplayRoundData round, object result, HashSet<object> seen, ProofHostCall call)
    {
        if (!ProofReplayBindings.IsResult(result))
            return (null, ProofRunRefusals.UNREADABLE, null);

        if (!seen.Add(result))
            return (null, ProofRunRefusals.DUPLICATE, null);

        if (!ProofReplayAnswerRules.IsWellFormed(result))
            return (null, ProofRunRefusals.UNREADABLE, null);

        var (ticket, fault) = TicketOf(result);
        var record = round.Packages.Find(package => package.Ticket == ticket);
        if (record is null)
            return fault.Length > 0 ? (null, null, fault) : (null, ProofRunRefusals.UNKNOWN_TICKET, null);

        var told = ProofReplayBindings.TicketOf(result);
        if (told is { Length: > 0 } && told != ticket)
            return (null, ProofRunRefusals.OTHER_PACKAGE, null);

        var copy = new ProofReplayCopyData { Ticket = ticket, Bound = told == ticket };
        switch (result)
        {
            case ProofProfileMadeData made when record.Verification == ProofResultWords.PROFILE:
                copy.Profile = made;
                break;
            case ProofChallengeExportData exported when record.Verification == ProofResultWords.CHALLENGE_EXPORT:
                copy.Challenge = exported;
                break;
            case ProofCompiledExportData exported when record.Verification == ProofResultWords.EXPORT_COMPILED:
                if (exported.ChallengeSha256 is { } read && read != record.Digests)
                    return (null, ProofRunRefusals.CONTENT, null);

                copy.Export = exported;
                break;
            case ProofReplayModulesData replayed when record.Verification == ProofResultWords.FAST:
                copy.Modules = replayed;
                if (replayed.FaultCode.Length == 0)
                {
                    if (await RowsAsync(replayed, record, call).ConfigureAwait(false) is not { } rows)
                        return (null, ProofRunRefusals.UNREADABLE, null);

                    copy.Rows = rows;
                }

                break;
            case ProofVerificationResultData verified when record.Verification == verified.Verification || verified.FaultCode.Length > 0:
                if (verified.FaultCode.Length == 0 && !SameInputs(verified, record))
                    return (null, ProofRunRefusals.CONTENT, null);

                copy.Verification = verified;
                break;
            default:
                return (null, ProofRunRefusals.OTHER_PACKAGE, null);
        }

        return (copy, null, fault.Length > 0 ? fault : null);
    }

    /// <summary>The ticket a result names and the node's fault it states.</summary>
    private static (string Ticket, string Fault) TicketOf(object result)
    {
        return result switch
        {
            ProofProfileMadeData made => (made.Ticket, made.FaultCode),
            ProofChallengeExportData exported => (exported.Ticket, exported.FaultCode),
            ProofCompiledExportData exported => (exported.Ticket, exported.FaultCode),
            ProofReplayModulesData replayed => (replayed.Ticket, replayed.FaultCode),
            ProofVerificationResultData verified => (verified.Ticket, verified.FaultCode),
            _ => ("", "")
        };
    }

    /// <summary>
    /// Whether a verification's copy names the inputs of its package where it names them: the challenge's export, and the
    /// export, unless the copy refused it for another identity than its package states (then it names what it read).
    /// </summary>
    private static bool SameInputs(ProofVerificationResultData result, ProofReplayPackageRecordData record)
    {
        var digests = record.Digests.Split(' ');
        var mismatch = result.Refusal is ProofRunRefusals.EXPORT_SIZE_MISMATCH or ProofRunRefusals.EXPORT_DIGEST_MISMATCH;
        return (result.ChallengeExportSha256 is null || result.ChallengeExportSha256 == digests[^1])
               && (mismatch || result.ExportSha256 is null || result.ExportSha256 == digests[0]);
    }

    /// <summary>The rows of a fast stage's copy, read from their blob and held to the batch; null when they cannot be.</summary>
    private static async Task<List<ProofModuleRowData>?> RowsAsync(ProofReplayModulesData replayed, ProofReplayPackageRecordData record, ProofHostCall call)
    {
        if (replayed.RowsBlobId == Guid.Empty || replayed.RowsBytes is < 1 or > ProofCompiledRules.MAX_MODULES_BYTES)
            return replayed.Modules == 0 && record.Batch.Count == 0 ? [] : null;

        try
        {
            var path = await call.Blobs.GetLocalPathAsync(replayed.RowsBlobId).ConfigureAwait(false);
            ProofPackageRules.EnsureFile(path, replayed.RowsBytes, replayed.RowsSha256, "the rows of a replay of modules");
            var rows = ProofPackageReader.Read<ProofModuleRowData>(path, ProofPackageKind.ModuleRows, record.Batch.Count, ProofCompiledRules.MAX_MODULE_FRAME_BYTES);
            return rows.All(ProofReplayAnswerRules.IsWellFormed) && rows.Select(row => row.Index).SequenceEqual(record.Batch) ? rows : null;
        }
        catch (Exception exception) when (exception is ProofPackageException or IOException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>The answers' order in the ledger: by what they say, never by when they came.</summary>
    private static string Order(ProofReplayStep step, ProofReplayCopyData copy)
    {
        var verification = copy.Verification?.Verification ?? step.Verifications[0];
        var view = ProofReplayKeys.View(copy, verification);
        return $"{copy.Ticket} {view.Key?.Digests} {view.Key?.Precheck} {view.Key?.Outcome} {view.Execution} {view.Fault} {view.Message}";
    }

    /// <summary>
    /// Settles the revision's profile once two machines agreed on it: its document as the nodes made it names it for
    /// every later package, and <c>proof-profile/1</c> is written from it as a blob of its own.
    /// </summary>
    private static async Task SettleProfileAsync(ProofReplayLedger ledger, ProofHostCall call)
    {
        var entry = ProofReplayRulings.Of(ledger, ProofReplayStep.PROFILE, ProofResultWords.PROFILE).SingleOrDefault();
        if (entry?.Ruling.Settled?.Copy.Profile?.Profile is not { } reference)
            return;

        var path = await call.Blobs.GetLocalPathAsync(reference.BlobId).ConfigureAwait(false);
        ProofProfileData document;
        try
        {
            ProofPackageRules.EnsureFile(path, reference.Bytes, reference.Sha256, "the profile's document");
            document = ProofCompiledInputs.ReadProfile(path);
        }
        catch (ProofPackageException)
        {
            // A document no copy could have made of what it says: the profile does not settle.
            return;
        }

        var manifest = ledger.Data.Inputs.Manifest;
        if (document.Id != reference.Id || document.Environment.ManifestSha256 != reference.ManifestSha256 || document.Mathlib.Commit != manifest.Mathlib
            || document.Lean.Version != manifest.Lean || document.Lean.Githash != manifest.LeanGithash)
            return;

        document.MachinesAgreed = entry.Ruling.MachinesAgreed;
        document.ReproducedFromSource = false;
        var json = Path.Combine(call.Folder, $"{Guid.NewGuid():N}-proof-profile.json");
        try
        {
            await using (var stream = File.Create(json))
                ProofProfileWriter.Write(stream, document);

            ledger.Data.ProfileData = document;
            ledger.Data.Profile = new ProofReplayProfileData
            {
                Reference = reference.Clone(),
                DocumentSha256 = ProofPackageCodec.HashFile(json),
                DocumentBytes = new FileInfo(json).Length,
                DocumentBlobId = await call.Blobs.UploadFileAsync(json).ConfigureAwait(false)
            };
        }
        finally
        {
            ProofNodeFolders.RemoveFile(json);
        }
    }

    #endregion
}
