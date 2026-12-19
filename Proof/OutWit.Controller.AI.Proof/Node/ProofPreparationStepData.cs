using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// One step of a preparation: the part, what was done with it, and what it took.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofPreparationStepData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofPreparationStepData other)
            return false;

        return Part.Is(other.Part)
               && Stage.Is(other.Stage)
               && Seconds.Is(other.Seconds, tolerance)
               && Bytes.Is(other.Bytes)
               && Files.Is(other.Files)
               && PeakBytes.Is(other.PeakBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofPreparationStepData Clone()
    {
        return new ProofPreparationStepData
        {
            Part = Part,
            Stage = Stage,
            Seconds = Seconds,
            Bytes = Bytes,
            Files = Files,
            PeakBytes = PeakBytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The part: <c>toolchain</c>, <c>library</c>, <c>module</c>, <c>loop</c>, <c>which</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Part { get; set; } = "";

    /// <summary>What was done: <c>fetch</c>, <c>unpack</c>, <c>verify</c>, <c>build</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Stage { get; set; } = "";

    /// <summary>The seconds.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public double Seconds { get; set; }

    /// <summary>The bytes fetched, unpacked, read or built.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long Bytes { get; set; }

    /// <summary>The files written or read.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Files { get; set; }

    /// <summary>The largest peak of the process trees the step ran; 0 when it ran none.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public long PeakBytes { get; set; }

    #endregion
}
