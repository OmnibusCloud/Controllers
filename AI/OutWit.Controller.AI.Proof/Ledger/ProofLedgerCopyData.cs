using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Delivery;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// One machine's answer to an entry as the run's ledger keeps it: the node's row without what says when or where it
/// was made (its ticket, its seconds, its peak), and whether the platform said which package it came back for. One
/// of the three rows is there, by what the fan-out asked.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofLedgerCopyData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofLedgerCopyData other)
            return false;

        return Bound.Is(other.Bound)
               && Check.Check(other.Check)
               && Challenge.Check(other.Challenge)
               && Confirm.Check(other.Confirm);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofLedgerCopyData Clone()
    {
        return new ProofLedgerCopyData
        {
            Bound = Bound,
            Check = Check?.Clone(),
            Challenge = Challenge?.Clone(),
            Confirm = Confirm?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether the platform told the server which package the answer came back for: only such an answer counts as a
    /// machine's of its own.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public bool Bound { get; set; }

    /// <summary>The row of an item; null in another fan-out.</summary>
    [MemoryPackOrder(1)]
    public ProofCheckRowData? Check { get; set; }

    /// <summary>The row of a challenge's export; null in another fan-out.</summary>
    [MemoryPackOrder(2)]
    public ProofChallengeRowData? Challenge { get; set; }

    /// <summary>The row of a confirmation; null in another fan-out.</summary>
    [MemoryPackOrder(3)]
    public ProofConfirmRowData? Confirm { get; set; }

    #endregion
}
