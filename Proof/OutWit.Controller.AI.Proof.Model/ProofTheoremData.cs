using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// One main theorem and the axioms it uses, as the settled copy of the comparator reported them
/// (sorted). The axioms are null when the comparator did not complete: no list is made up.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofTheoremData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofTheoremData other)
            return false;

        return Name.Is(other.Name)
               && Axioms.Is(other.Axioms);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofTheoremData Clone()
    {
        return new ProofTheoremData
        {
            Name = Name,
            Axioms = Axioms == null ? null : [.. Axioms]
        };
    }

    #endregion

    #region Properties

    /// <summary>The theorem's name, namespace included.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary>The axioms it uses, sorted; null when the comparator did not complete.</summary>
    [MemoryPackOrder(1)]
    public List<string>? Axioms { get; set; }

    #endregion
}
