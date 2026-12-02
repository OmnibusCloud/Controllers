using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Challenge;

/// <summary>
/// One module of a challenge: its name (part of the statement: private and auxiliary names carry it),
/// its Lean text, and the SHA-256 of the text's UTF-8 bytes.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofChallengeModuleData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeModuleData other)
            return false;

        return Name.Is(other.Name)
               && Text.Is(other.Text)
               && Sha256.Is(other.Sha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeModuleData Clone()
    {
        return new ProofChallengeModuleData
        {
            Name = Name,
            Text = Text,
            Sha256 = Sha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary>
    /// <c>text</c>: at most 65,536 bytes of UTF-8; it may import the profile's modules and earlier modules
    /// of the challenge, nothing else.
    /// </summary>
    [MemoryPackOrder(1)]
    public string Text { get; set; } = "";

    /// <summary><c>sha256</c>: of the text's UTF-8 bytes.</summary>
    [MemoryPackOrder(2)]
    public string Sha256 { get; set; } = "";

    #endregion
}
