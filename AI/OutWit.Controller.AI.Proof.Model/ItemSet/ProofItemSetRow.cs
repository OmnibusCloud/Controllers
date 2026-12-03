using System.Diagnostics.CodeAnalysis;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// One row of an item set as its reader gives it: where the row stands, what of it goes through to its
/// result whatever became of it (the id, the label, the tags), and either the item with its challenge
/// key or the refusal. Exactly one of the two is there.
/// </summary>
public sealed class ProofItemSetRow
{
    #region Constructors

    internal ProofItemSetRow(int line, ProofItemData item, string key)
    {
        Line = line;
        Index = item.Index;
        Id = item.Id;
        Expected = item.Expected;
        Tags = item.Tags;
        Item = item;
        Key = key;
        IsAccepted = true;
    }

    internal ProofItemSetRow(int line, int index, ProofRefusalData refusal, string expected = ProofRunWords.NONE, string tags = "")
    {
        Line = line;
        Index = index;
        Id = refusal.Id;
        Expected = expected;
        Tags = tags;
        Refusal = refusal;
    }

    #endregion

    #region Properties

    /// <summary>The line of the set the row stands on, from 1; blank lines are counted.</summary>
    public int Line { get; }

    /// <summary>The row's place among the rows of the set, from 0: refused rows are counted, blank lines are not.</summary>
    public int Index { get; }

    /// <summary>The row's id; empty for a refused row whose id could not be read.</summary>
    public string Id { get; }

    /// <summary>The row's label, <c>accepted</c> or <c>not_accepted</c>; <c>none</c> without one, or when the label could not be read.</summary>
    public string Expected { get; }

    /// <summary>The row's tags; empty without them, or when they could not be read.</summary>
    public string Tags { get; }

    /// <summary>The item as it travels to a node; null when the row was refused.</summary>
    public ProofItemData? Item { get; }

    /// <summary>The item's challenge key (<see cref="Keys.ProofKeys.Challenge"/>); null when the row was refused.</summary>
    public string? Key { get; }

    /// <summary>Why the row was refused; null when it was taken.</summary>
    public ProofRefusalData? Refusal { get; }

    /// <summary>Whether the row was taken.</summary>
    [MemberNotNullWhen(true, nameof(Item), nameof(Key))]
    [MemberNotNullWhen(false, nameof(Refusal))]
    public bool IsAccepted { get; }

    #endregion
}
