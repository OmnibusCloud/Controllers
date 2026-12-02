using System.Text.Json.Serialization;
using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The options of a <c>replay</c> (<c>proof.replayOptions@1</c>), for <c>ProofReplay</c> and
/// <c>ProofReplayPreflight</c>. The caps at 0 mean "computed from the export's size" (<see
/// cref="ProofReplayOptionsRules"/> holds the ceilings). The permitted axioms hold a value of their own
/// when empty (no axiom at all), so a new instance holds the standard three. No option chooses a kernel
/// or a sandbox.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.replayOptions@1</c>: an
/// application that is not .NET sends the options of a <c>replay</c> as a document of this type, each
/// member by its name in camel case, a member left out at its default. A member the options do not have
/// is refused there, never passed over.
/// </para>
/// </summary>
[JobDocumentContract("proof.replayOptions@1")]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofReplayOptionsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayOptionsData other)
            return false;

        return Stages.Is(other.Stages)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative)
               && MemoryCapMb.Is(other.MemoryCapMb)
               && WallCapMinutes.Is(other.WallCapMinutes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayOptionsData Clone()
    {
        return new ProofReplayOptionsData
        {
            Stages = Stages,
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative,
            MemoryCapMb = MemoryCapMb,
            WallCapMinutes = WallCapMinutes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>stages</c>: <c>full</c>, <c>fast</c> or <c>both</c>; the export form takes <c>full</c> only.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public ProofStages Stages { get; set; }

    /// <summary>
    /// <c>permitted_axioms</c>: passed to the comparator, at most 64 names; an empty list permits none,
    /// <c>sorryAx</c> is refused whatever, and native axioms are permitted only by <see
    /// cref="AllowNative"/>. A new instance holds the standard three.
    /// </summary>
    [MemoryPackOrder(1)]
    public List<string> PermittedAxioms { get; set; } = [.. ProofAxioms.STANDARD];

    /// <summary><c>allow_native</c>: accept native-evaluation axioms.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public bool AllowNative { get; set; }

    /// <summary>
    /// <c>memory_cap_mb</c>: 0: each verification's cap from the export's size; otherwise every
    /// verification's cap in MiB, at most 24,576.
    /// </summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int MemoryCapMb { get; set; }

    /// <summary>
    /// <c>wall_cap_min</c>: 0: each verification's wall cap from the export's size; otherwise minutes, at
    /// most 480.
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int WallCapMinutes { get; set; }

    #endregion
}
