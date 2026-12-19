using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// Everything a <c>check</c> row is settled from: whether the set refused the item or no node answered
/// it, the first answer, the sampled re-check and the dispute round when there were any, the
/// confirmation, the item's label, and the binding of the row's results.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofRowStateData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofRowStateData other)
            return false;

        return Status.Is(other.Status)
               && Code.Is(other.Code)
               && First.Check(other.First)
               && Recheck.Check(other.Recheck)
               && Dispute.Check(other.Dispute)
               && Confirmation.Check(other.Confirmation)
               && Expected.Is(other.Expected)
               && Binding.Is(other.Binding)
               && Flip.Is(other.Flip);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofRowStateData Clone()
    {
        return new ProofRowStateData
        {
            Status = Status,
            Code = Code,
            First = First?.Clone(),
            Recheck = Recheck?.Clone(),
            Dispute = Dispute?.Clone(),
            Confirmation = Confirmation?.Clone(),
            Expected = Expected,
            Binding = Binding,
            Flip = Flip
        };
    }

    #endregion

    #region Properties

    /// <summary><c>ok</c> when a node answered; <c>refused</c> or <c>no_result</c> otherwise.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Status { get; set; } = "";

    /// <summary>
    /// For <c>refused</c> the sanitizer's code, for <c>no_result</c> what the nodes said last; empty for
    /// <c>ok</c>.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Code { get; set; } = "";

    /// <summary>
    /// The answer the row had before any re-check: of the machine that checked the item, or of the two that were
    /// asked when that one gave none; null when no node answered.
    /// </summary>
    [MemoryPackOrder(2)]
    public ProofRowAnswerData? First { get; set; }

    /// <summary>The re-check's answer; null when the row was not sampled.</summary>
    [MemoryPackOrder(3)]
    public ProofRowAnswerData? Recheck { get; set; }

    /// <summary>The dispute round's answer; null when there was none.</summary>
    [MemoryPackOrder(4)]
    public ProofRowAnswerData? Dispute { get; set; }

    /// <summary>The confirmation of the settled answer's export; null when none was asked for.</summary>
    [MemoryPackOrder(5)]
    public ProofRowConfirmationData? Confirmation { get; set; }

    /// <summary>The item's label: <c>accepted</c>, <c>not_accepted</c> or <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string Expected { get; set; } = "";

    /// <summary>Whether the row's results were bound: <c>bound</c> or <c>unbound</c>.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public string Binding { get; set; } = "";

    /// <summary>Whether two answers to the item, of any round, stand on either side of the budget.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public bool Flip { get; set; }

    #endregion
}
