using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// One package a round of a <c>replay</c> sent, as the ledger keeps it: its ticket, the verification it asks for, the
/// package of the first round it stands for (a package sent again is a package of its own, of a ticket of its own), the
/// batch of modules (the fast stage), why it was sent again, and the caps its copies run under.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofReplayPackageRecordData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayPackageRecordData other)
            return false;

        return Ticket.Is(other.Ticket)
               && Verification.Is(other.Verification)
               && Key.Is(other.Key)
               && Cause.Is(other.Cause)
               && Batch.Is(other.Batch)
               && Caps.Check(other.Caps)
               && Digests.Is(other.Digests);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayPackageRecordData Clone()
    {
        return new ProofReplayPackageRecordData
        {
            Ticket = Ticket,
            Verification = Verification,
            Key = Key,
            Cause = Cause,
            Batch = [.. Batch],
            Caps = Caps?.Clone(),
            Digests = Digests
        };
    }

    #endregion

    #region Properties

    /// <summary>The package's ticket. Never written to a document.</summary>
    [MemoryPackOrder(0)]
    public string Ticket { get; set; } = "";

    /// <summary>The verification it asks for.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Verification { get; set; } = "";

    /// <summary>What the package stands for across the rounds: its verification, and for the fast stage its batch's place.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Key { get; set; } = "";

    /// <summary>Why it was sent again (<c>copies_short</c>, or a dispute's cause); empty in the first round.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Cause { get; set; } = "";

    /// <summary>The modules of the batch, by their places in the manifest's list (the fast stage); empty otherwise.</summary>
    [MemoryPackOrder(4)]
    public List<int> Batch { get; set; } = [];

    /// <summary>The caps its copies run under; null: the controller's own.</summary>
    [MemoryPackOrder(5)]
    public ProofCapsData? Caps { get; set; }

    /// <summary>
    /// The input digests a copy must name: the export's and the challenge's export's SHA-256 (the full stage), the
    /// challenge's export's (the compiled form's export); empty otherwise.
    /// </summary>
    [MemoryPackOrder(6)]
    public string Digests { get; set; } = "";

    #endregion
}
