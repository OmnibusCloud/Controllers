using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// The settled confirmation of an accepted item's export: its result, the refusal's code, how it was
/// settled, how many copies were asked and how many machines' confirmations agreed.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofRowConfirmationData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofRowConfirmationData other)
            return false;

        return Result.Is(other.Result)
               && Code.Is(other.Code)
               && SettledBy.Is(other.SettledBy)
               && Copies.Is(other.Copies)
               && Machines.Is(other.Machines);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofRowConfirmationData Clone()
    {
        return new ProofRowConfirmationData
        {
            Result = Result,
            Code = Code,
            SettledBy = SettledBy,
            Copies = Copies,
            Machines = Machines
        };
    }

    #endregion

    #region Properties

    /// <summary><c>confirmed</c>, <c>refused</c>, <c>disputed</c>, <c>unavailable</c> or <c>not_asked</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Result { get; set; } = "";

    /// <summary>
    /// For <c>refused</c>: <c>statement_mismatch</c>, <c>axioms_refused</c> or <c>kernel_rejected</c>;
    /// empty otherwise.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Code { get; set; } = "";

    /// <summary><c>one_copy</c>, <c>copies</c> or <c>dispute</c>; empty when nothing settled.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string SettledBy { get; set; } = "";

    /// <summary>The copies asked.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Copies { get; set; }

    /// <summary>The machines whose confirmations agreed.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Machines { get; set; }

    #endregion
}
