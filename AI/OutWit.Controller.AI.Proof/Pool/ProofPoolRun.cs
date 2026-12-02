namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// What a run of the pool came to: one row for every item, in the items' order, and what the
/// run did.
/// </summary>
internal sealed class ProofPoolRun
{
    #region Properties

    /// <summary>The rows, one an item, in the order the items were given.</summary>
    public required IReadOnlyList<ProofPoolRow> Rows { get; init; }

    /// <summary>What the run did.</summary>
    public required ProofPoolStats Stats { get; init; }

    /// <summary>The run's wall-clock seconds, from its start to its last row.</summary>
    public required double Seconds { get; init; }

    #endregion
}
