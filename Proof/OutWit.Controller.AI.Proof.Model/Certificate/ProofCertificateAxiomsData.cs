using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// Axiom integrity: the word, the union of the axioms the theorems use, and how many of them are
/// native-evaluation axioms; the union and the count are null when the comparator did not complete.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateAxiomsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateAxiomsData other)
            return false;

        return Result.Is(other.Result)
               && Used.Is(other.Used)
               && Native.Is(other.Native);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateAxiomsData Clone()
    {
        return new ProofCertificateAxiomsData
        {
            Result = Result,
            Used = Used == null ? null : [.. Used],
            Native = Native
        };
    }

    #endregion

    #region Properties

    /// <summary><c>result</c>: <c>standard</c>, <c>extended</c>, <c>refused</c>, <c>not_checked</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Result { get; set; } = "";

    /// <summary><c>used</c>: the union of the theorems' axioms, sorted; null when the comparator did not complete.</summary>
    [MemoryPackOrder(1)]
    public List<string>? Used { get; set; }

    /// <summary><c>native</c>: native-evaluation axioms among them; null when the comparator did not complete.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int? Native { get; set; }

    #endregion
}
