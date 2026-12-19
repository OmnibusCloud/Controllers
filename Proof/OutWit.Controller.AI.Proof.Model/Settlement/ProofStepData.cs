using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// One step of a <c>replay</c> as the host settled it from its copies: how it ended, what it came to,
/// the refusal it states, how it was settled and by how many copies and bound machines. The steps are
/// those of the pipeline (the profile, the challenge's export, the compiled form's export, the fast
/// stage, the caps, the pre-check, <c>compare</c>, <c>kernel</c>); a step that never ran is not there
/// at all, so nothing of it is made up.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofStepData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofStepData other)
            return false;

        return Step.Is(other.Step)
               && Execution.Is(other.Execution)
               && Outcome.Is(other.Outcome)
               && Refusal.Is(other.Refusal)
               && SettledBy.Is(other.SettledBy)
               && Dispute.Is(other.Dispute)
               && CopiesAsked.Is(other.CopiesAsked)
               && CopiesCompleted.Is(other.CopiesCompleted)
               && MachinesAgreed.Is(other.MachinesAgreed)
               && Axioms.Is(other.Axioms)
               && UnheldCap.Is(other.UnheldCap)
               && UnheldNeed.Is(other.UnheldNeed);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofStepData Clone()
    {
        return new ProofStepData
        {
            Step = Step,
            Execution = Execution,
            Outcome = Outcome,
            Refusal = Refusal,
            SettledBy = SettledBy,
            Dispute = Dispute,
            CopiesAsked = CopiesAsked,
            CopiesCompleted = CopiesCompleted,
            MachinesAgreed = MachinesAgreed,
            Axioms = [.. Axioms],
            UnheldCap = UnheldCap,
            UnheldNeed = UnheldNeed
        };
    }

    #endregion

    #region Properties

    /// <summary>The step: a verification's word, or <c>caps</c>, <c>precheck</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Step { get; set; } = "";

    /// <summary>The settled execution: <c>completed</c>, or why the step did not complete.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Execution { get; set; } = "";

    /// <summary>
    /// What the step came to: an outcome of <c>compare</c>, <c>kernel</c> and <c>fast</c>; <c>accepted</c>
    /// for any other step that produced what it makes or passed; <c>undetermined</c> when it did not
    /// complete, refused, or its dispute stands.
    /// </summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Outcome { get; set; } = "";

    /// <summary>The refusal the step settled (a pre-check code, or one a certificate states); empty without one.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Refusal { get; set; } = "";

    /// <summary>
    /// <c>one_copy</c>, <c>copies</c> or <c>dispute</c>; empty when nothing settled (no copy completed, a
    /// step of the host's own).
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string SettledBy { get; set; } = "";

    /// <summary>
    /// The outcome of the step's dispute round (<c>resolved</c>, <c>no_majority</c>, <c>too_few_copies</c>,
    /// <c>surplus_copies</c>); empty when there was none.
    /// </summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Dispute { get; set; } = "";

    /// <summary>The copies asked for.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int CopiesAsked { get; set; }

    /// <summary>The copies that completed.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int CopiesCompleted { get; set; }

    /// <summary>The bound copies of one fan-out that gave the settled answer.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int MachinesAgreed { get; set; }

    /// <summary>
    /// <c>compare</c>: the union of the theorems' axioms as the settled copies audited them, sorted; empty
    /// otherwise.
    /// </summary>
    [MemoryPackOrder(9)]
    public List<string> Axioms { get; set; } = [];

    /// <summary>
    /// The memory cap, in bytes, its packages ran under that no machine of the group could hold: every copy of the step,
    /// in every round, ended with the node's fault <c>memory_insufficient</c> and none ran; 0 otherwise, and 0 for a step
    /// whose packages carried no cap (<see cref="UnheldNeed"/>).
    /// </summary>
    [ToString]
    [MemoryPackOrder(10)]
    public long UnheldCap { get; set; }

    /// <summary>
    /// For a step whose packages carried no cap, the memory, in bytes, its work needs of a machine and no machine of the
    /// group had: every copy ended with <c>memory_insufficient</c> and none ran; 0 otherwise.
    /// </summary>
    [ToString]
    [MemoryPackOrder(11)]
    public long UnheldNeed { get; set; }

    #endregion
}
