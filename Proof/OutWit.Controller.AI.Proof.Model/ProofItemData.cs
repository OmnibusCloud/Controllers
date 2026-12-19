using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// One item of a <c>check</c> set as it travels to a node: its place in the set, its id, the challenge
/// and the solution as the set gave them, the namespaces it opens, its label and its tags. A node
/// sanitizes and assembles the texts again with the same code as the host, so every machine elaborates
/// the same bytes.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofItemData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofItemData other)
            return false;

        return Index.Is(other.Index)
               && Id.Is(other.Id)
               && Challenge.Is(other.Challenge)
               && Solution.Is(other.Solution)
               && Open.Is(other.Open)
               && Expected.Is(other.Expected)
               && Tags.Is(other.Tags);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofItemData Clone()
    {
        return new ProofItemData
        {
            Index = Index,
            Id = Id,
            Challenge = Challenge,
            Solution = Solution,
            Open = [.. Open],
            Expected = Expected,
            Tags = Tags
        };
    }

    #endregion

    #region Properties

    /// <summary><c>index</c>: the item's place in the set from 0, refused items counted, blank lines not.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary><c>id</c>: the item's name, 1 to 64 of <c>A-Z a-z 0-9 . _ -</c>, unique in its set.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Id { get; set; } = "";

    /// <summary>
    /// <c>challenge</c>: the trusted statement, one theorem whose proof is <c>sorry</c>, at most 16,384
    /// bytes of UTF-8.
    /// </summary>
    [MemoryPackOrder(2)]
    public string Challenge { get; set; } = "";

    /// <summary>
    /// <c>solution</c>: the candidate, a proof body or a full declaration of the challenge's name, at most
    /// 65,536 bytes of UTF-8.
    /// </summary>
    [MemoryPackOrder(3)]
    public string Solution { get; set; } = "";

    /// <summary>
    /// <c>open</c>: the namespaces the item opens after the profile's, one entry a line, in order, at most
    /// 16.
    /// </summary>
    [MemoryPackOrder(4)]
    public List<string> Open { get; set; } = [];

    /// <summary>
    /// <c>expected</c>: the dataset's label, <c>accepted</c> or <c>not_accepted</c>; <c>none</c> without
    /// one.
    /// </summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Expected { get; set; } = ProofRunWords.NONE;

    /// <summary><c>tags</c>: passed through to the row, at most 256 characters.</summary>
    [MemoryPackOrder(6)]
    public string Tags { get; set; } = "";

    #endregion
}
