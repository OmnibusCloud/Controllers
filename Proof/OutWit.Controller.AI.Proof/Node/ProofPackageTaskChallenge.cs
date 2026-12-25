using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The challenges of a package exported, once each, with the axioms of the job's policy: what every
/// confirmation of the items that state them is judged against. The node makes a challenge's key again
/// from its text, so an export never stands under the key of another statement. A challenge that does
/// not elaborate on the profile is a <c>challenge_error</c> with Lean's first error, and has no export.
/// </summary>
internal sealed class ProofPackageTaskChallenge : ProofPackageTask<ProofChallengeEntryData>
{
    #region Constants

    private static readonly string[] VERIFICATIONS = [ProofResultWords.CHALLENGE_EXPORT];

    #endregion

    #region Constructors

    /// <summary>Makes the task.</summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofPackageTaskChallenge(ProofNode node, IWitBlobService blobs, ILogger logger)
        : base(node, blobs, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override int IndexOf(ProofChallengeEntryData entry)
    {
        return entry.Index;
    }

    /// <inheritdoc />
    protected override void EnsureEntries(IReadOnlyList<ProofChallengeEntryData> entries, ProofCheckOptionsData options)
    {
        if (entries.Any(entry => entry.Key is null || entry.Challenge is null || entry.Open is null || entry.Open.Any(line => line is null)))
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "a challenge of the package lacks a text");

        if (entries.Any(entry => Read(entry) == null))
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "a challenge of the package is refused here, or is not the one its key was made of");

        if (entries.DistinctBy(entry => entry.Key).Count() != entries.Count)
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the package holds a challenge twice");
    }

    /// <inheritdoc />
    protected override IEnumerable<ProofExportBlobData?> Work(ProofPackageRun<ProofChallengeEntryData> run, string path, CancellationToken token)
    {
        var rows = new ProofChallengeRowData[run.Entries.Count];
        var causes = new ProofCheckCause[run.Entries.Count];
        var policy = ProofConfirmPolicy.Of(run.Options.PermittedAxioms, run.Options.AllowNative);
        ProofNodePlaces.Run(run.Entries.Count, Places(run), (index, ending) =>
        {
            var entry = run.Entries[index];
            var (challenge, open) = Read(entry)!.Value;
            var request = new ProofChallengeRequest
            {
                Key = entry.Key,
                Header = new ProofLangHeader { Imports = ProofCheckItem.IMPORTS },
                Challenge = challenge,
                Open = open,
                Folder = Path.Combine(run.Folder, "challenge-" + entry.Index),
                MemoryCap = ProofPackageTaskCheck.MEMORY_CAP,
                Policy = policy
            };
            try
            {
                var result = Node.Lean.Challenge(run.Setup, request, ending);
                ending.ThrowIfCancellationRequested();
                causes[index] = result.Cause;
                rows[index] = Row(run, entry, result, ending);
                run.Progress.Checked();
            }
            finally
            {
                ProofNodeFolders.Remove(request.Folder);
            }
        }, token);

        ProofNodeFaults.EnsureWorked(causes);
        ProofPackageWriter.Write(path, ProofPackageKind.ChallengeRows, rows);
        return rows.Select(row => row.Export);
    }

    #endregion

    #region Tools

    private ProofChallengeRowData Row(ProofPackageRun<ProofChallengeEntryData> run, ProofChallengeEntryData entry, ProofChallengeResult result, CancellationToken token)
    {
        var export = result.Export;
        run.Tally.Ran(result.Execution, result.Seconds, export?.PeakMemory ?? 0);
        var sent = export is { IsExported: true } ? Exports.Send(export, token) : null;
        if (export is { IsExported: false })
            Logger.LogWarning("Proof: challenge {Index} elaborated and has no export: {Outcome}: {Reason}", entry.Index, export.Outcome, export.Reason);

        return new ProofChallengeRowData
        {
            Index = entry.Index,
            Key = entry.Key,
            ExportKey = result.ExportKey,
            Ticket = run.Package.Ticket,
            Verdict = ProofCheckWords.Of(result.Verdict),
            Execution = ProofCheckRows.IsUnavailable(result.Cause) ? ProofResultWords.UNAVAILABLE : ProofCheckWords.Of(result.Execution),
            Message = ProofCheckMessages.Cut(result.FirstError),
            Errors = result.Errors,
            Export = sent,
            Seconds = result.Seconds + (export?.Seconds ?? 0),
            PeakBytes = export?.PeakMemory ?? 0
        };
    }

    /// <summary>An entry's challenge and namespaces as the sanitizer accepts them; null when it refuses one, or when they are not what the entry's key was made of.</summary>
    private static (ProofLangChallenge Challenge, IReadOnlyList<ProofLangOpen> Open)? Read(ProofChallengeEntryData entry)
    {
        if (entry.Open.Count > ProofInputLimits.OPEN_ENTRIES || ProofLangSanitizer.Challenge(entry.Challenge) is not { IsAccepted: true } challenge)
            return null;

        var open = entry.Open.Select(ProofLangSanitizer.Open).ToList();
        if (open.Any(line => !line.IsAccepted))
            return null;

        IReadOnlyList<ProofLangOpen> entries = [.. open.Select(line => line.Value!)];
        return string.Equals(ProofChallengeExport.Key(ProofProfilePins.MANIFEST_SHA256, challenge.Value, entries), entry.Key, StringComparison.Ordinal) ? (challenge.Value, entries) : null;
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override IReadOnlyCollection<string> Verifications => VERIFICATIONS;

    /// <inheritdoc />
    protected override ProofPackageKind Entries => ProofPackageKind.Challenges;

    /// <inheritdoc />
    protected override ProofProfileUse Use => ProofProfileUse.Check;

    /// <inheritdoc />
    protected override long Share => 0;

    #endregion
}
