using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// One answer a round of a <c>replay</c> took in: the ticket of the package it answers, whether the platform said it
/// came back for that package (bound), whether it was more than the package was asked for, and the answer itself, of the
/// kind its step returns (exactly one of them; a fast stage's answer with its modules' rows as the host read them from
/// their blob). Nothing in it names a machine, and the ledger keeps the answers in an order of their content, never of
/// their arrival.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofReplayCopyData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayCopyData other)
            return false;

        return Ticket.Is(other.Ticket)
               && Bound.Is(other.Bound)
               && Surplus.Is(other.Surplus)
               && Profile.Check(other.Profile)
               && Challenge.Check(other.Challenge)
               && Export.Check(other.Export)
               && Modules.Check(other.Modules)
               && Rows.Is(other.Rows)
               && Verification.Check(other.Verification);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayCopyData Clone()
    {
        return new ProofReplayCopyData
        {
            Ticket = Ticket,
            Bound = Bound,
            Surplus = Surplus,
            Profile = Profile?.Clone(),
            Challenge = Challenge?.Clone(),
            Export = Export?.Clone(),
            Modules = Modules?.Clone(),
            Rows = [.. Rows.Select(row => row.Clone())],
            Verification = Verification?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The ticket of the package it answers. Never written to a document.</summary>
    [MemoryPackOrder(0)]
    public string Ticket { get; set; } = "";

    /// <summary>Whether the platform said it came back for that very package (Grid 1.4.0 and later).</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public bool Bound { get; set; }

    /// <summary>Whether its package had more answers than it was asked for.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public bool Surplus { get; set; }

    /// <summary>A copy of <c>Proof.MakeProfile</c>.</summary>
    [MemoryPackOrder(3)]
    public ProofProfileMadeData? Profile { get; set; }

    /// <summary>A copy of <c>Proof.ChallengeExport</c>.</summary>
    [MemoryPackOrder(4)]
    public ProofChallengeExportData? Challenge { get; set; }

    /// <summary>A copy of <c>Proof.ExportCompiled</c>.</summary>
    [MemoryPackOrder(5)]
    public ProofCompiledExportData? Export { get; set; }

    /// <summary>A copy of <c>Proof.ReplayModules</c>.</summary>
    [MemoryPackOrder(6)]
    public ProofReplayModulesData? Modules { get; set; }

    /// <summary>The rows of a copy of <c>Proof.ReplayModules</c>, in the batch's order; empty otherwise.</summary>
    [MemoryPackOrder(7)]
    public List<ProofModuleRowData> Rows { get; set; } = [];

    /// <summary>A copy of <c>Proof.Compare</c> or <c>Proof.Kernel</c>.</summary>
    [MemoryPackOrder(8)]
    public ProofVerificationResultData? Verification { get; set; }

    #endregion
}
