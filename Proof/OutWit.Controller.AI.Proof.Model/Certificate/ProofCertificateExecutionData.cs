using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>Execution integrity: the word, the binding, and the disputes and lies counted.</summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateExecutionData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateExecutionData other)
            return false;

        return Result.Is(other.Result)
               && Binding.Is(other.Binding)
               && Disputes.Is(other.Disputes)
               && Lies.Is(other.Lies);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateExecutionData Clone()
    {
        return new ProofCertificateExecutionData
        {
            Result = Result,
            Binding = Binding,
            Disputes = Disputes,
            Lies = Lies
        };
    }

    #endregion

    #region Properties

    /// <summary><c>result</c>: <c>two_machines</c>, <c>one_machine</c>, <c>disputed</c>, <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Result { get; set; } = "";

    /// <summary><c>binding</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Binding { get; set; } = "";

    /// <summary><c>disputes</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Disputes { get; set; }

    /// <summary><c>lies</c>: completed copies against the settled answer.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Lies { get; set; }

    #endregion
}
