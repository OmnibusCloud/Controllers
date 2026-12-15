using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// Measures checks: packages of the fixed items (<see cref="ProofBenchmarkItems"/>), never fewer than a whole one, since
/// the profile's import is the package's and not an item's. The rate serves the activities of a project's compiled form
/// too, which run the same profile's programs.
/// </summary>
internal sealed class ProofBenchmarkCheck : ProofBenchmarkShare<ProofItemData, ProofCheckRowData>
{
    #region Constructors

    /// <summary>Makes the measurement of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="budget">The most time it takes; null: a measurement's own.</param>
    public ProofBenchmarkCheck(ProofNode node, ILogger logger, TimeSpan? budget = null)
        : base(node, logger, budget)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override Task<IReadOnlyList<ProofItemData>> EntriesAsync(ProofLeanSetup setup, IWitBlobService blobs, string folder, CancellationToken token)
    {
        return Task.FromResult<IReadOnlyList<ProofItemData>>([.. ProofBenchmarkItems.ALL.Select((item, index) => new ProofItemData
        {
            Index = index,
            Id = item.Id,
            Challenge = item.Challenge,
            Solution = item.Solution
        })]);
    }

    /// <inheritdoc />
    protected override ProofPackageTask<ProofItemData> TaskOf(IWitBlobService blobs)
    {
        return new ProofPackageTaskCheck(Node, blobs, Logger);
    }

    /// <inheritdoc />
    protected override int IndexOf(ProofItemData entry)
    {
        return entry.Index;
    }

    /// <inheritdoc />
    protected override (ProofBenchmarkJudgement Judgement, string Said) Judge(ProofItemData entry, ProofCheckRowData row)
    {
        var expected = ProofCheckWords.Of(ProofBenchmarkItems.ALL[entry.Index].Verdict);
        var said = $"{entry.Id} came to {row.Row.Verdict}, {row.Row.Execution}, {(row.Export == null ? "without" : "with")} an export: {row.Row.Error?.Message}";
        if (row.Row.Execution != ProofResultWords.COMPLETED)
            return (ProofBenchmarkJudgement.None, said);

        return row.Row.Verdict != expected ? (ProofBenchmarkJudgement.Wrong, said)
            : expected == ProofResultWords.ACCEPTED && row.Export == null ? (ProofBenchmarkJudgement.None, said)
            : (ProofBenchmarkJudgement.Right, said);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Check;

    /// <inheritdoc />
    protected override ProofProfileUse Use => ProofProfileUse.Check;

    /// <inheritdoc />
    protected override string Verification => ProofResultWords.CHECK;

    /// <inheritdoc />
    protected override ProofPackageKind Entries => ProofPackageKind.Items;

    /// <inheritdoc />
    protected override ProofPackageKind Rows => ProofPackageKind.Rows;

    /// <inheritdoc />
    protected override long Share => 0;

    /// <inheritdoc />
    protected override int Least => ProofBenchmarkCut.PACKAGE;

    #endregion
}
