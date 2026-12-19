using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>What a node must report to take an activity: the least memory.</summary>
public sealed class ProofNodeNeedData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofNodeNeedData other)
            return false;

        return Activity.Is(other.Activity)
               && MemoryBytes.Is(other.MemoryBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofNodeNeedData Clone()
    {
        return new ProofNodeNeedData
        {
            Activity = Activity,
            MemoryBytes = MemoryBytes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>activity</c>: the activity's name.</summary>
    [ToString]
    public string Activity { get; set; } = "";

    /// <summary><c>memory_bytes</c>: the least memory a node must report.</summary>
    [ToString]
    public long MemoryBytes { get; set; }

    #endregion
}
