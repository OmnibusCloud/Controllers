using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// Measures confirmations: one pair of exports (<see cref="ProofBenchmarkPair"/>) confirmed as a run's packages are, each
/// entry's two blobs fetched, unpacked, held to their records, pre-checked and compared. Every entry has a blob of the
/// challenge's export of its own, as in a run nearly every confirmation is another challenge's. It needs the
/// toolchain and no library. The rate serves a replay's verifications too.
/// </summary>
internal sealed class ProofBenchmarkConfirm : ProofBenchmarkShare<ProofConfirmEntryData, ProofConfirmRowData>
{
    #region Constructors

    /// <summary>Makes the measurement of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="budget">The most time it takes; null: a measurement's own.</param>
    public ProofBenchmarkConfirm(ProofNode node, ILogger logger, TimeSpan? budget = null)
        : base(node, logger, budget)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<ProofConfirmEntryData>> EntriesAsync(ProofLeanSetup setup, IWitBlobService blobs, string folder, CancellationToken token)
    {
        // Its programs are waited for, on a thread of their own.
        var pair = await Task.Factory.StartNew(() => Node.Lean.Pair(setup, Path.Combine(folder, "pair"), token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
            .ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (pair.Problem.Length > 0)
        {
            Logger.LogWarning("Proof: the benchmark's pair of exports was not made: {Problem}", pair.Problem);
            return [];
        }

        Logger.LogInformation("Proof: the benchmark's pair: the proof's export {Solution} bytes, the challenge's {Challenge}", pair.Solution!.Bytes, pair.Challenge!.Bytes);
        var asked = pair.Request(folder);
        var solutions = await SendAsync(asked.Solution, 1, blobs, token).ConfigureAwait(false);
        var challenges = await SendAsync(asked.Challenge, ProofBenchmarkCut.PACKAGE, blobs, token).ConfigureAwait(false);
        return
        [
            .. challenges.Select((challenge, index) => new ProofConfirmEntryData
            {
                Index = index,
                Key = asked.Key,
                ChallengeKey = asked.ChallengeKey,
                ChallengeExportKey = asked.ChallengeExportKey,
                Theorem = asked.Theorem,
                Solution = solutions[0],
                Challenge = challenge
            })
        ];
    }

    /// <inheritdoc />
    protected override ProofPackageTask<ProofConfirmEntryData> TaskOf(IWitBlobService blobs)
    {
        return new ProofPackageTaskConfirm(Node, blobs, Logger);
    }

    /// <inheritdoc />
    protected override int IndexOf(ProofConfirmEntryData entry)
    {
        return entry.Index;
    }

    /// <inheritdoc />
    protected override (ProofBenchmarkJudgement Judgement, string Said) Judge(ProofConfirmEntryData entry, ProofConfirmRowData row)
    {
        var said = $"the pair was not confirmed: {row.Outcome}, {row.Execution} {row.Refusal}: {row.Message}";
        return row.Result == ProofRunWords.CONFIRMED ? (ProofBenchmarkJudgement.Right, "")
            : row.Execution == ProofResultWords.COMPLETED ? (ProofBenchmarkJudgement.Wrong, said)
            : (ProofBenchmarkJudgement.None, said);
    }

    #endregion

    #region Tools

    /// <summary>Packs an export, as the machine that made it does, and stores it as blobs of its own.</summary>
    private static async Task<List<ProofExportBlobData>> SendAsync(ProofConfirmExport export, int times, IWitBlobService blobs, CancellationToken token)
    {
        var packed = export.Path + ".zst";
        var (bytes, sha256) = ProofExportPacking.Pack(export.Path, packed, token);
        var sent = new List<ProofExportBlobData>();
        for (var time = 0; time < times; time++)
            sent.Add(new ProofExportBlobData { BlobId = await blobs.UploadFileAsync(packed).ConfigureAwait(false), BlobSha256 = sha256, BlobBytes = bytes, Sha256 = export.Sha256, Bytes = export.Bytes });

        File.Delete(packed);
        return sent;
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Confirm;

    /// <inheritdoc />
    protected override ProofProfileUse Use => ProofProfileUse.Confirm;

    /// <inheritdoc />
    protected override string Verification => ProofResultWords.CONFIRM;

    /// <inheritdoc />
    protected override ProofPackageKind Entries => ProofPackageKind.Confirmations;

    /// <inheritdoc />
    protected override ProofPackageKind Rows => ProofPackageKind.ConfirmationRows;

    /// <inheritdoc />
    protected override long Share => ProofConfirmRequest.LEAST_SHARE;

    #endregion
}
