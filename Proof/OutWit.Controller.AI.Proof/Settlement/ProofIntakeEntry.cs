using OutWit.Controller.AI.Proof.Delivery;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the server keeps of one entry of a package it sent while it reads the answers to it: what a row must
/// repeat, and how many lines an error can stand on. The entry's texts are not kept.
/// </summary>
internal sealed class ProofIntakeEntry
{
    #region Properties

    /// <summary>The entry's index.</summary>
    public required int Index { get; init; }

    /// <summary>An item's id; empty for another entry.</summary>
    public string Id { get; init; } = "";

    /// <summary>A challenge's key, a confirmation's key; empty for an item.</summary>
    public string Key { get; init; } = "";

    /// <summary>The lines of an item's challenge.</summary>
    public int ChallengeLines { get; init; }

    /// <summary>The lines of an item's solution.</summary>
    public int SolutionLines { get; init; }

    /// <summary>What is to be confirmed; null for another entry.</summary>
    public ProofConfirmEntryData? Asked { get; init; }

    #endregion
}
