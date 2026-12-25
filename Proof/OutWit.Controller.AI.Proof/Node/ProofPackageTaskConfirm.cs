using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The confirmations of a package: each candidate's export, which another machine's check returned,
/// judged by the toolchain's comparator against its challenge's export under the job's axiom policy.
/// Both come as blobs and are held to their records. A confirmation needs the toolchain and no library,
/// and the memory of two exports, so a machine too small to check proofs confirms them.
/// <para>
/// A candidate whose export or key is not what its record states is a refusal of that confirmation, and
/// the others go on: the blobs come from different machines.
/// </para>
/// </summary>
internal sealed class ProofPackageTaskConfirm : ProofPackageTask<ProofConfirmEntryData>
{
    #region Constants

    private static readonly string[] VERIFICATIONS = [ProofResultWords.CONFIRM];

    #endregion

    #region Constructors

    /// <summary>Makes the task.</summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofPackageTaskConfirm(ProofNode node, IWitBlobService blobs, ILogger logger)
        : base(node, blobs, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override int IndexOf(ProofConfirmEntryData entry)
    {
        return entry.Index;
    }

    /// <inheritdoc />
    protected override void EnsureEntries(IReadOnlyList<ProofConfirmEntryData> entries, ProofCheckOptionsData options)
    {
        if (entries.Any(entry => entry.Key is null || entry.ChallengeKey is null || entry.ChallengeExportKey is null || string.IsNullOrEmpty(entry.Theorem)
                                 || !ProofExportDelivery.IsWellFormed(entry.Solution) || !ProofExportDelivery.IsWellFormed(entry.Challenge)))
            throw new ProofPackageException(ProofResultWords.PACKAGE_INVALID, "a confirmation of the package names no theorem, no key, or no export a node takes");
    }

    /// <inheritdoc />
    protected override IEnumerable<ProofExportBlobData?> Work(ProofPackageRun<ProofConfirmEntryData> run, string path, CancellationToken token)
    {
        var rows = new ProofConfirmRowData[run.Entries.Count];
        var policy = ProofConfirmPolicy.Of(run.Options.PermittedAxioms, run.Options.AllowNative);
        var challenges = new ProofConfirmChallenges(run.Entries.Select(entry => entry.Challenge), Exports, run.Folder);
        ProofNodePlaces.Run(run.Entries.Count, Places(run), (index, ending) =>
        {
            var entry = run.Entries[index];
            var folder = Path.Combine(run.Folder, "confirm-" + entry.Index);
            try
            {
                var result = Confirm(run, entry, policy, challenges, folder, ending);
                ending.ThrowIfCancellationRequested();
                run.Tally.Ran(result.Execution, result.PeakMemory);
                rows[index] = Row(run, entry, result);
            }
            catch (ProofPackageException refused)
            {
                ending.ThrowIfCancellationRequested();
                Logger.LogWarning("Proof: confirmation {Index} is refused: {Code}: {Reason}", entry.Index, refused.Code, refused.Message);
                rows[index] = Refused(run, entry, refused);
            }
            finally
            {
                challenges.Done(entry.Challenge);
                ProofNodeFolders.Remove(folder);
            }

            run.Progress.Checked();
        }, token);

        EnsureWorked(rows);
        ProofPackageWriter.Write(path, ProofPackageKind.ConfirmationRows, rows);

        // A confirmation makes no export.
        return [];
    }

    #endregion

    #region Tools

    private ProofConfirmResult Confirm(ProofPackageRun<ProofConfirmEntryData> run, ProofConfirmEntryData entry, ProofConfirmPolicy policy, ProofConfirmChallenges challenges,
        string folder, CancellationToken token)
    {
        // The key binds the answer to the challenge, to the candidate's export and to the policy: another one is another confirmation.
        if (!string.Equals(entry.Key, policy.ConfirmationKey(entry.ChallengeKey, entry.Solution.Sha256), StringComparison.Ordinal))
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the confirmation's key is not the one of its challenge, its export and its axiom policy");

        var challenge = challenges.Get(entry.Challenge, token);
        Directory.CreateDirectory(folder);
        var solution = Path.Combine(folder, "solution.ndjson");
        Exports.Fetch(entry.Solution, solution, token);
        var request = new ProofConfirmRequest
        {
            Folder = folder,
            Theorem = entry.Theorem,
            ChallengeKey = entry.ChallengeKey,
            Policy = policy,
            Solution = new ProofConfirmExport { Path = solution, Sha256 = entry.Solution.Sha256, Bytes = entry.Solution.Bytes },
            Challenge = new ProofConfirmExport { Path = challenge, Sha256 = entry.Challenge.Sha256, Bytes = entry.Challenge.Bytes },
            ChallengeExportKey = entry.ChallengeExportKey,
            Lean = ProofProfilePins.LEAN_VERSION,
            MemoryCap = ProofConfirmRequest.CapOf(entry.Solution.Bytes + entry.Challenge.Bytes)
        };
        return Node.Lean.Confirm(run.Setup, request, token);
    }

    /// <summary>When no confirmation could be made for want of the machine's memory or of any blob, the package has no answer from this machine.</summary>
    private static void EnsureWorked(IReadOnlyCollection<ProofConfirmRowData> rows)
    {
        if (rows.All(row => row.Refusal == ProofResultWords.MEMORY_INSUFFICIENT))
            throw ProofNodeFaults.Memory();

        if (rows.All(row => row.Refusal == ProofResultWords.DOWNLOAD_FAILED))
            throw new ProofPackageException(ProofResultWords.DOWNLOAD_FAILED, "no export of the package could be fetched");
    }

    private static ProofConfirmRowData Row(ProofPackageRun<ProofConfirmEntryData> run, ProofConfirmEntryData entry, ProofConfirmResult result)
    {
        return new ProofConfirmRowData
        {
            Index = entry.Index,
            Key = result.Key,
            Ticket = run.Package.Ticket,
            Result = result.Result,
            Outcome = result.Outcome,
            Execution = result.Execution,
            Refusal = result.Refusal,
            Message = result.Message,
            SolutionSha256 = result.SolutionSha256,
            ChallengeSha256 = result.ChallengeSha256,
            Seconds = result.Seconds,
            PeakBytes = result.PeakMemory
        };
    }

    private static ProofConfirmRowData Refused(ProofPackageRun<ProofConfirmEntryData> run, ProofConfirmEntryData entry, ProofPackageException refused)
    {
        return new ProofConfirmRowData
        {
            Index = entry.Index,
            Key = entry.Key,
            Ticket = run.Package.Ticket,
            Outcome = ProofResultWords.UNDETERMINED,
            Execution = ProofResultWords.NONE,
            Refusal = refused.Code,
            Message = ProofCheckMessages.Cut(refused.Message)
        };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override IReadOnlyCollection<string> Verifications => VERIFICATIONS;

    /// <inheritdoc />
    protected override ProofPackageKind Entries => ProofPackageKind.Confirmations;

    /// <inheritdoc />
    protected override ProofProfileUse Use => ProofProfileUse.Confirm;

    /// <inheritdoc />
    protected override long Share => ProofConfirmRequest.LEAST_SHARE;

    #endregion
}
