using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The caps of one verification as a <c>replay</c> preflight states them (<c>proof.cap@1</c>): whether
/// the figures are known, and only then the memory, the wall time and how many machines of the pool
/// have that cap free. A cap that depends on an export that does not exist yet is
/// <c>pending_artifacts</c>: the host computes it from the verified artifacts' sizes before dispatch,
/// and past the ceiling it is the refusal <c>cap_over_ceiling</c>.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.cap@1</c>, as a part of the
/// <c>replay</c> preflight's document.
/// </para>
/// </summary>
[JobDocumentContract("proof.cap@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCapData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCapData other)
            return false;

        return Verification.Is(other.Verification)
               && State.Is(other.State)
               && MemoryBytes.Is(other.MemoryBytes)
               && WallSeconds.Is(other.WallSeconds)
               && Machines.Is(other.Machines);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCapData Clone()
    {
        return new ProofCapData
        {
            Verification = Verification,
            State = State,
            MemoryBytes = MemoryBytes,
            WallSeconds = WallSeconds,
            Machines = Machines
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// The verification the cap is of: <c>compare</c>, <c>kernel</c>, <c>fast</c>, <c>challenge_export</c>,
    /// <c>export_compiled</c>, <c>profile</c>.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verification { get; set; } = "";

    /// <summary><c>resolved</c> or <c>pending_artifacts</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string State { get; set; } = "";

    /// <summary>The memory cap in bytes; null unless resolved.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public long? MemoryBytes { get; set; }

    /// <summary>The wall cap in seconds; null unless resolved.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long? WallSeconds { get; set; }

    /// <summary>
    /// The pool's machines with that cap free, when the server can say; null otherwise, and unless
    /// resolved.
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int? Machines { get; set; }

    #endregion
}
