using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// What the settlement of one chunk rests on (<see cref="VisionRulings.Settle"/>): its frames, its first answers
/// (the main fan-out's, and the repair round's when that one answered it) with whether two of them came back bound
/// within one fan-out and whether a fan-out gave it more answers than it asked for, the dispute round's answers
/// when it was sent there, every result put to it, and why it went out again in the repair round.
/// </summary>
internal sealed class VisionChunkCase
{
    #region Properties

    /// <summary>Its index in the plan.</summary>
    public required int Index { get; init; }

    /// <summary>Its frames, ascending.</summary>
    public required IReadOnlyList<int> Frames { get; init; }

    /// <summary>Its first answers: the main fan-out's, with the repair round's when it answered.</summary>
    public required IReadOnlyList<VisionCopy> First { get; init; }

    /// <summary>Whether two of the first answers came back bound within one fan-out: two machines.</summary>
    public bool TwoMachines { get; init; }

    /// <summary>Whether a fan-out of the first answers gave it more answers than it asked for.</summary>
    public bool Surplus { get; init; }

    /// <summary>The dispute round's answers; null when it was not sent there.</summary>
    public IReadOnlyList<VisionCopy>? Votes { get; init; }

    /// <summary>How many of the dispute round's unbound answers may be second answers of a machine, given back for the slots of other chunks that came back short.</summary>
    public int Borrowable { get; init; }

    /// <summary>Every result put to it, every round, in the order they were read.</summary>
    public required IReadOnlyList<VisionLedgerAnswerData> Answers { get; init; }

    /// <summary>Why it went out again in the repair round; empty when it did not.</summary>
    public string RepairReason { get; init; } = "";

    #endregion
}
