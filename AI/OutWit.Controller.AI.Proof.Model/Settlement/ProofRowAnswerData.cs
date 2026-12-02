using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// One settled answer about a <c>check</c> item: the first answer of the machine that checked it, the
/// answer of its re-check's two copies, or that of the dispute round. Its verdict, how the settled
/// copy's process ended and on which path, how many answers gave it and on how many bound machines, and
/// for a dispute round its outcome.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofRowAnswerData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofRowAnswerData other)
            return false;

        return Verdict.Is(other.Verdict)
               && Execution.Is(other.Execution)
               && Path.Is(other.Path)
               && Copies.Is(other.Copies)
               && Machines.Is(other.Machines)
               && Dispute.Is(other.Dispute);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofRowAnswerData Clone()
    {
        return new ProofRowAnswerData
        {
            Verdict = Verdict,
            Execution = Execution,
            Path = Path,
            Copies = Copies,
            Machines = Machines,
            Dispute = Dispute
        };
    }

    #endregion

    #region Properties

    /// <summary>The verdict; empty for a re-check whose two copies did not agree.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verdict { get; set; } = "";

    /// <summary>How the settled copy's process ended.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Execution { get; set; } = "";

    /// <summary>The path of the settled copy: <c>pool</c> or <c>fresh</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Path { get; set; } = "";

    /// <summary>The answers that gave the verdict.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Copies { get; set; }

    /// <summary>The bound machines among them.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Machines { get; set; }

    /// <summary>
    /// A dispute round's outcome (<c>resolved</c>, or the outcome of a dispute that stands); empty
    /// otherwise.
    /// </summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Dispute { get; set; } = "";

    #endregion
}
