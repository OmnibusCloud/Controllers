using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// Measures the exports of challenges: those of the fixed items (<see cref="ProofBenchmarkItems"/>). Every one of them is
/// a fresh program and an exporter, each with an import of the profile, where a check has those for its acceptances
/// alone, so the two activities weigh a machine's memory and its processors otherwise and each has its own rate.
/// </summary>
internal sealed class ProofBenchmarkChallenge : ProofBenchmarkShare<ProofChallengeEntryData, ProofChallengeRowData>
{
    #region Constructors

    /// <summary>Makes the measurement of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="budget">The most time it takes; null: a measurement's own.</param>
    public ProofBenchmarkChallenge(ProofNode node, ILogger logger, TimeSpan? budget = null)
        : base(node, logger, budget)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override Task<IReadOnlyList<ProofChallengeEntryData>> EntriesAsync(ProofLeanSetup setup, IWitBlobService blobs, string folder, CancellationToken token)
    {
        return Task.FromResult<IReadOnlyList<ProofChallengeEntryData>>([.. ProofBenchmarkItems.ALL.Select((item, index) => new ProofChallengeEntryData
        {
            Index = index,
            Key = ProofChallengeExport.Key(ProofProfilePins.MANIFEST_SHA256, ProofLangSanitizer.Challenge(item.Challenge).Value!, []),
            Challenge = item.Challenge
        })]);
    }

    /// <inheritdoc />
    protected override ProofPackageTask<ProofChallengeEntryData> TaskOf(IWitBlobService blobs)
    {
        return new ProofPackageTaskChallenge(Node, blobs, Logger);
    }

    /// <inheritdoc />
    protected override int IndexOf(ProofChallengeEntryData entry)
    {
        return entry.Index;
    }

    /// <inheritdoc />
    protected override (ProofBenchmarkJudgement Judgement, string Said) Judge(ProofChallengeEntryData entry, ProofChallengeRowData row)
    {
        var said = $"the challenge of {ProofBenchmarkItems.ALL[entry.Index].Id} came to {row.Verdict}, {row.Execution}, {(row.Export == null ? "without" : "with")} an export: {row.Message}";
        return row.Execution != ProofResultWords.COMPLETED ? (ProofBenchmarkJudgement.None, said)
            : row.Verdict != ProofResultWords.ACCEPTED ? (ProofBenchmarkJudgement.Wrong, said)
            : row.Export == null ? (ProofBenchmarkJudgement.None, said)
            : (ProofBenchmarkJudgement.Right, said);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Challenges;

    /// <inheritdoc />
    protected override ProofProfileUse Use => ProofProfileUse.Check;

    /// <inheritdoc />
    protected override string Verification => ProofResultWords.CHALLENGE_EXPORT;

    /// <inheritdoc />
    protected override ProofPackageKind Entries => ProofPackageKind.Challenges;

    /// <inheritdoc />
    protected override ProofPackageKind Rows => ProofPackageKind.ChallengeRows;

    /// <inheritdoc />
    protected override long Share => 0;

    #endregion
}
