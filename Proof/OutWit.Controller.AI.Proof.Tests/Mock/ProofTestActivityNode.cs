using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>A node as a host sees it: an id of its own and what it measured, by default the engine's unmeasured result.</summary>
internal sealed class ProofTestActivityNode : IWitEngineActivityNode
{
    #region Constructors

    /// <summary>Makes a node.</summary>
    /// <param name="measured">What it measured; null: nothing.</param>
    public ProofTestActivityNode(IWitBenchmarkResult? measured = null)
    {
        BenchmarkResult = measured ?? WitBenchmarkResult.Default;
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public Guid NodeId { get; } = Guid.NewGuid();

    /// <inheritdoc />
    public IWitBenchmarkResult BenchmarkResult { get; }

    #endregion
}
