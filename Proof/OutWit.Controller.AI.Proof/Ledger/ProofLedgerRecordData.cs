using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Delivery;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// What one entry of a fan-out came to: every entry that was asked has a record, also one nobody answered. Its
/// answers stand in the order of their own bytes, so that nothing of the ledger follows from when or from where
/// they came.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofLedgerRecordData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofLedgerRecordData other)
            return false;

        return Index.Is(other.Index)
               && Key.Is(other.Key)
               && Fate.Is(other.Fate)
               && Surplus.Is(other.Surplus)
               && Asked.Check(other.Asked)
               && Copies.Is(other.Copies)
               && Package.Is(other.Package);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofLedgerRecordData Clone()
    {
        return new ProofLedgerRecordData
        {
            Index = Index,
            Key = Key,
            Fate = Fate,
            Surplus = Surplus,
            Asked = Asked?.Clone(),
            Copies = [.. Copies.Select(item => item.Clone())],
            Package = Package
        };
    }

    #endregion

    #region Properties

    /// <summary>The entry's index: an item's place in the set, or the place of a challenge or a confirmation in its plan.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The challenge key of a challenge, the confirmation key of a confirmation; empty for an item.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Key { get; set; } = "";

    /// <summary>
    /// Why the entry has no answer, or fewer than were asked for, as the machines or the server said last; empty
    /// when as many came as were asked for.
    /// </summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Fate { get; set; } = "";

    /// <summary>Whether more answers came for its package than were asked for.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public bool Surplus { get; set; }

    /// <summary>What was asked to be confirmed: the two exports; null for another entry.</summary>
    [MemoryPackOrder(4)]
    public ProofConfirmEntryData? Asked { get; set; }

    /// <summary>The answers taken.</summary>
    [MemoryPackOrder(5)]
    public List<ProofLedgerCopyData> Copies { get; set; } = [];

    /// <summary>
    /// The place in its fan-out of the package the entry was sent in: the entries of one package of the first fan-out
    /// were answered by one machine. It stays in the ledger; no document names a package.
    /// </summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int Package { get; set; }

    #endregion
}
