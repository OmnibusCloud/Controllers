using System.Text.Json.Serialization;
using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The options of a <c>check</c> run (<c>proof.checkOptions@1</c>), for <c>ProofRun</c> and
/// <c>ProofPreflight</c>. A number that is 0, and a text that is empty, means "not set: the default"
/// (<see cref="ProofCheckOptionsRules"/> holds the defaults and the ceilings). Three members hold a
/// value of their own at 0 or empty, so a new instance holds their default there: the permitted axioms
/// (an empty list permits none), the share confirmed and the share checked again.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.checkOptions@1</c>: an application
/// that is not .NET sends the options of a <c>check</c> run as a document of this type, each member by
/// its name in camel case, a member left out at its default. A member the options do not have (the
/// documents' name of an option, a misspelt name) is refused there, never passed over: passed over, it
/// would leave its option at the default without a word, and the run would run under other options than
/// its lab asked for.
/// </para>
/// </summary>
[JobDocumentContract("proof.checkOptions@1")]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCheckOptionsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCheckOptionsData other)
            return false;

        return Profile.Is(other.Profile)
               && MaxHeartbeats.Is(other.MaxHeartbeats)
               && HardCapSeconds.Is(other.HardCapSeconds)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative)
               && Confirm.Is(other.Confirm)
               && ConfirmRate.Is(other.ConfirmRate, tolerance)
               && RecheckRate.Is(other.RecheckRate, tolerance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCheckOptionsData Clone()
    {
        return new ProofCheckOptionsData
        {
            Profile = Profile,
            MaxHeartbeats = MaxHeartbeats,
            HardCapSeconds = HardCapSeconds,
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative,
            Confirm = Confirm,
            ConfirmRate = ConfirmRate,
            RecheckRate = RecheckRate
        };
    }

    #endregion

    #region Properties

    /// <summary><c>profile</c>: the <c>check</c> profile's id; empty: the controller's.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Profile { get; set; } = "";

    /// <summary>
    /// <c>max_heartbeats</c>: Lean's budget of an item, the verdict's measure, 1 to 2,000,000; 0: the
    /// default.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long MaxHeartbeats { get; set; }

    /// <summary>
    /// <c>hard_cap_s</c>: the wall cap of an item, a safety net and never the measure, 1 to 600; 0: the
    /// default.
    /// </summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int HardCapSeconds { get; set; }

    /// <summary>
    /// <c>permitted_axioms</c>: the axioms an accepted proof may use, at most 64 names; an empty list
    /// permits none. <c>sorryAx</c> is refused whatever the list names, and a native-evaluation axiom is
    /// permitted only by <see cref="AllowNative"/>. A new instance holds the standard three.
    /// </summary>
    [MemoryPackOrder(3)]
    public List<string> PermittedAxioms { get; set; } = [.. ProofAxioms.STANDARD];

    /// <summary>
    /// <c>allow_native</c>: accept native-evaluation axioms; the documents then say the proof trusts the
    /// compiler.
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public bool AllowNative { get; set; }

    /// <summary><c>confirm</c>: confirm every accepted item on two machines, or a share.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public ProofConfirm Confirm { get; set; }

    /// <summary>
    /// <c>confirm_rate</c>: with <c>sample</c>, the share of accepted items confirmed, 0 to 1. A new
    /// instance holds the default, 1.
    /// </summary>
    [ToString]
    [MemoryPackOrder(6)]
    public double ConfirmRate { get; set; } = ProofCheckOptionsRules.DEFAULT_CONFIRM_RATE;

    /// <summary>
    /// <c>recheck_rate</c>: the share of the items settled on one machine's word that are checked again on two
    /// machines, 0 to 1, drawn among the accepted items and among the others apart; 0 samples nothing, and any other
    /// rate at least 50 a job of each (all, when fewer are eligible); 1 checks every such item again. A new instance
    /// holds the default, 0.02.
    /// </summary>
    [ToString]
    [MemoryPackOrder(7)]
    public double RecheckRate { get; set; } = ProofCheckOptionsRules.DEFAULT_RECHECK_RATE;

    #endregion
}
