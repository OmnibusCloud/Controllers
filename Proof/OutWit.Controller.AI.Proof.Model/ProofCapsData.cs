using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The caps a copy runs under: its memory and its wall time. The job's own, or the ones the host
/// computed from the verified artifacts' sizes before dispatch, always within the ceiling.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCapsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCapsData other)
            return false;

        return MemoryBytes.Is(other.MemoryBytes)
               && WallSeconds.Is(other.WallSeconds);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCapsData Clone()
    {
        return new ProofCapsData
        {
            MemoryBytes = MemoryBytes,
            WallSeconds = WallSeconds
        };
    }

    #endregion

    #region Properties

    /// <summary>The memory cap of the copy's whole process tree, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public long MemoryBytes { get; set; }

    /// <summary>The wall cap of the copy's whole process tree, in seconds.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long WallSeconds { get; set; }

    #endregion
}
