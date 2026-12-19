using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What one step of a copy of the compiled form cost: its seconds and the peak of its process tree.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofCompiledStepData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCompiledStepData other)
            return false;

        return Step.Is(other.Step)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCompiledStepData Clone()
    {
        return new ProofCompiledStepData
        {
            Step = Step,
            Seconds = Seconds,
            PeakBytes = PeakBytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The step: <c>unpack</c>, <c>export</c>, <c>precheck</c>, <c>check</c>, <c>pack</c>, <c>replay</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Step { get; set; } = "";

    /// <summary>Its wall-clock seconds.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public double Seconds { get; set; }

    /// <summary>The peak memory of its process tree, as the platform measures it; 0 when it started none.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public long PeakBytes { get; set; }

    #endregion
}
