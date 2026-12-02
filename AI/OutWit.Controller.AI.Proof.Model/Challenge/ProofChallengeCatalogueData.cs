using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Challenge;

/// <summary>
/// The catalogue entry a challenge was taken from, as the job names it: its id, the Mathlib revision it
/// is for, and the SHA-256 of its text.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofChallengeCatalogueData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeCatalogueData other)
            return false;

        return Id.Is(other.Id)
               && Revision.Is(other.Revision)
               && Sha256.Is(other.Sha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeCatalogueData Clone()
    {
        return new ProofChallengeCatalogueData
        {
            Id = Id,
            Revision = Revision,
            Sha256 = Sha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>id</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Id { get; set; } = "";

    /// <summary><c>revision</c>: the Mathlib commit the entry is for.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Revision { get; set; } = "";

    /// <summary><c>sha256</c>: of the entry's text.</summary>
    [MemoryPackOrder(2)]
    public string Sha256 { get; set; } = "";

    #endregion
}
