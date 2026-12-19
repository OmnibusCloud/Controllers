using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The rule a <c>replay</c>'s caps are computed by when its options leave them at 0: per verification a
/// floor and a share of memory a gigabyte of export, a wall time's base and its part a gigabyte, and
/// the commit a Windows node keeps free.
/// </summary>
public sealed class ProofCapsRuleData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCapsRuleData other)
            return false;

        return CompareFloorBytes.Is(other.CompareFloorBytes)
               && CompareBytesPerGb.Is(other.CompareBytesPerGb)
               && KernelFloorBytes.Is(other.KernelFloorBytes)
               && KernelBytesPerGb.Is(other.KernelBytesPerGb)
               && WallBaseSeconds.Is(other.WallBaseSeconds)
               && WallPerGbSeconds.Is(other.WallPerGbSeconds)
               && WindowsFreeCommitFloorBytes.Is(other.WindowsFreeCommitFloorBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCapsRuleData Clone()
    {
        return new ProofCapsRuleData
        {
            CompareFloorBytes = CompareFloorBytes,
            CompareBytesPerGb = CompareBytesPerGb,
            KernelFloorBytes = KernelFloorBytes,
            KernelBytesPerGb = KernelBytesPerGb,
            WallBaseSeconds = WallBaseSeconds,
            WallPerGbSeconds = WallPerGbSeconds,
            WindowsFreeCommitFloorBytes = WindowsFreeCommitFloorBytes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>compare</c>'s least memory cap, in bytes.</summary>
    [ToString]
    public long CompareFloorBytes { get; set; }

    /// <summary><c>compare</c>'s memory a gigabyte of the two exports, in bytes.</summary>
    [ToString]
    public long CompareBytesPerGb { get; set; }

    /// <summary><c>kernel</c>'s least memory cap, in bytes.</summary>
    [ToString]
    public long KernelFloorBytes { get; set; }

    /// <summary><c>kernel</c>'s memory a gigabyte of the solution's export, in bytes.</summary>
    [ToString]
    public long KernelBytesPerGb { get; set; }

    /// <summary>The wall cap's base, in seconds.</summary>
    [ToString]
    public long WallBaseSeconds { get; set; }

    /// <summary>The wall cap a gigabyte of the solution's export, in seconds.</summary>
    [ToString]
    public long WallPerGbSeconds { get; set; }

    /// <summary>The commit a Windows node keeps free of the machine's, in bytes.</summary>
    [ToString]
    public long WindowsFreeCommitFloorBytes { get; set; }

    #endregion
}
