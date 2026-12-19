using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// One confirmation to make under a package's axiom policy: an accepted item's export and its challenge's,
/// each a blob, with the keys that bind them. The node reckons the keys again.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
internal sealed partial class ProofConfirmEntryData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofConfirmEntryData other)
            return false;

        return Index.Is(other.Index)
               && Key.Is(other.Key)
               && ChallengeKey.Is(other.ChallengeKey)
               && ChallengeExportKey.Is(other.ChallengeExportKey)
               && Theorem.Is(other.Theorem)
               && Solution.Check(other.Solution)
               && Challenge.Check(other.Challenge);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofConfirmEntryData Clone()
    {
        return new ProofConfirmEntryData
        {
            Index = Index,
            Key = Key,
            ChallengeKey = ChallengeKey,
            ChallengeExportKey = ChallengeExportKey,
            Theorem = Theorem,
            Solution = Solution.Clone(),
            Challenge = Challenge.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The confirmation's place in its run.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The confirmation key.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Key { get; set; } = "";

    /// <summary>The challenge key of its items.</summary>
    [MemoryPackOrder(2)]
    public string ChallengeKey { get; set; } = "";

    /// <summary>The key the challenge's export was made for.</summary>
    [MemoryPackOrder(3)]
    public string ChallengeExportKey { get; set; } = "";

    /// <summary>The theorem, by its full name.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Theorem { get; set; } = "";

    /// <summary>The accepted item's export.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public ProofExportBlobData Solution { get; set; } = new();

    /// <summary>The challenge's export.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public ProofExportBlobData Challenge { get; set; } = new();

    #endregion
}
