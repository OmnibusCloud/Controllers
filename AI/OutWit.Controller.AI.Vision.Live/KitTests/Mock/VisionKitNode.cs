using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Live.KitTests.Mock;

/// <summary>One of the kit's in-process nodes: an id and the default benchmark.</summary>
internal sealed class VisionKitNode : IWitEngineActivityNode
{
    #region Properties

    /// <inheritdoc />
    public Guid NodeId { get; } = Guid.NewGuid();

    /// <inheritdoc />
    public IWitBenchmarkResult BenchmarkResult => WitBenchmarkResult.Default;

    #endregion
}
