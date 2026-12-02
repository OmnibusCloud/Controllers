using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A run of the golden set on the fresh path: the items in their order, the result of every item
/// the layer took, by id, and the run's seconds.
/// </summary>
internal sealed class ProofLeanGoldenRun
{
    #region Properties

    /// <summary>The items, in the order they were given.</summary>
    public required IReadOnlyList<ProofLeanGoldenItem> Items { get; init; }

    /// <summary>The results, by item id; none for the items the layer refused.</summary>
    public required IReadOnlyDictionary<string, ProofCheckResult> Results { get; init; }

    /// <summary>The run's wall-clock seconds.</summary>
    public required double Seconds { get; init; }

    #endregion
}
