using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One environment variable a step of a reader's recipe sets for its program alone, on top of the reader's own
/// environment: its name and its value, a path in it relative to the step's folder.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateVariableData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateVariableData other)
            return false;

        return Name.Is(other.Name)
               && Value.Is(other.Value);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateVariableData Clone()
    {
        return new ProofCertificateVariableData
        {
            Name = Name,
            Value = Value
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>: a name a shell takes for a variable.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary><c>value</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Value { get; set; } = "";

    #endregion
}
