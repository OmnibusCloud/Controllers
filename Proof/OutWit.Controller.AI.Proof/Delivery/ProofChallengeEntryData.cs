using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// One challenge to elaborate and export for a package's axiom policy: its key and what it is made of. The
/// node reckons the key again from the texts.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
internal sealed partial class ProofChallengeEntryData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeEntryData other)
            return false;

        return Index.Is(other.Index)
               && Key.Is(other.Key)
               && Challenge.Is(other.Challenge)
               && Open.Is(other.Open);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeEntryData Clone()
    {
        return new ProofChallengeEntryData
        {
            Index = Index,
            Key = Key,
            Challenge = Challenge,
            Open = [.. Open]
        };
    }

    #endregion

    #region Properties

    /// <summary>The entry's place in its run.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The challenge key.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Key { get; set; } = "";

    /// <summary>The challenge's text, as the item set gave it.</summary>
    [MemoryPackOrder(2)]
    public string Challenge { get; set; } = "";

    /// <summary>The <c>open</c> entries of its items, in order.</summary>
    [MemoryPackOrder(3)]
    public List<string> Open { get; set; } = [];

    #endregion
}
