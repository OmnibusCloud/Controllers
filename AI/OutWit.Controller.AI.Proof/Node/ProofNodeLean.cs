using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The toolchain's own programs, every one of them under the node's admission. A fresh run of an
/// item that the machine ended rather than the item is run once more (<see cref="ProofLeanRetry"/>),
/// as the run again of a pooled acceptance, the exporter and a challenge's elaboration are.
/// </summary>
internal sealed class ProofNodeLean : IProofNodeLean
{
    #region Fields

    private readonly ProofDegreeAdmission m_admission;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes them.
    /// </summary>
    /// <param name="admission">What each process takes its share from.</param>
    public ProofNodeLean(ProofDegreeAdmission admission)
    {
        ArgumentNullException.ThrowIfNull(admission);

        m_admission = admission;
    }

    #endregion

    #region IProofNodeLean

    /// <inheritdoc />
    public ProofPoolRun Pool(ProofLeanSetup setup, IReadOnlyList<ProofLeanItem> items, ProofPoolOptions options, CancellationToken token)
    {
        return ProofPool.Run(setup, items, new ProofPoolOptions
        {
            Degree = options.Degree,
            Folder = options.Folder,
            RecycleItems = options.RecycleItems,
            RecycleGrowth = options.RecycleGrowth,
            MemoryCap = options.MemoryCap,
            ImportCap = options.ImportCap,
            ImportAttempts = options.ImportAttempts,
            Admission = m_admission,
            Fresh = options.Fresh,
            Progress = options.Progress
        }, token);
    }

    /// <inheritdoc />
    public ProofCheckResult Check(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token)
    {
        return ProofLeanRetry.Run(() => ProofLeanRun.Check(setup, item, token, module: true, m_admission), ProofLeanRetry.IsEndedByMachine, m_admission, token);
    }

    /// <inheritdoc />
    public ProofLeanExportResult Written(ProofLeanSetup setup, ProofLeanItem item, ProofCheckResult result, CancellationToken token)
    {
        return ProofCheckExports.Written(setup, item, result, m_admission, token);
    }

    /// <inheritdoc />
    public ProofLeanExportResult Again(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token)
    {
        return ProofCheckExports.Again(setup, item, m_admission, token);
    }

    /// <inheritdoc />
    public ProofChallengeResult Challenge(ProofLeanSetup setup, ProofChallengeRequest request, CancellationToken token)
    {
        return ProofChallengeExport.Run(setup, request, m_admission, token);
    }

    /// <inheritdoc />
    public ProofChallengeReplayResult ReplayChallenge(ProofLeanSetup revision, ProofChallengeReplayRequest request, CancellationToken token)
    {
        return ProofChallengeReplay.Run(revision, request, m_admission, token);
    }

    /// <inheritdoc />
    public ProofConfirmResult Confirm(ProofLeanSetup setup, ProofConfirmRequest request, CancellationToken token)
    {
        return ProofConfirmRun.Run(setup, request, m_admission, token);
    }

    /// <inheritdoc />
    public ProofBenchmarkPair Pair(ProofLeanSetup setup, string folder, CancellationToken token)
    {
        return ProofBenchmarkPair.Make(setup, folder, m_admission, token);
    }

    #endregion
}
