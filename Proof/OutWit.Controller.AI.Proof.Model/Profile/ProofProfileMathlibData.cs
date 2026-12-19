using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Profile;

/// <summary>A profile's Mathlib revision: its full commit and its tag, when it has one.</summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileMathlibData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileMathlibData other)
            return false;

        return Commit.Is(other.Commit)
               && Tag.Is(other.Tag);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileMathlibData Clone()
    {
        return new ProofProfileMathlibData
        {
            Commit = Commit,
            Tag = Tag
        };
    }

    #endregion

    #region Properties

    /// <summary><c>commit</c>: 40 hexadecimal digits.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Commit { get; set; } = "";

    /// <summary><c>tag</c>; null when the commit has none.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string? Tag { get; set; }

    #endregion
}
