using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Profile;

/// <summary>
/// The digest of one kind of compiled file of an environment (<c>olean</c>, <c>olean_server</c>,
/// <c>olean_private</c>, <c>ir</c>).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileKindData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileKindData other)
            return false;

        return Kind.Is(other.Kind)
               && Sha256.Is(other.Sha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileKindData Clone()
    {
        return new ProofProfileKindData
        {
            Kind = Kind,
            Sha256 = Sha256
        };
    }

    #endregion

    #region Properties

    /// <summary>The kind.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Kind { get; set; } = "";

    /// <summary>The digest.</summary>
    [MemoryPackOrder(1)]
    public string Sha256 { get; set; } = "";

    #endregion
}
