using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What the capabilities document says that the model package does not hold: the controller's and the
/// model's versions, the pinned <c>check</c> profile, the kernels with their threads, the rule of the
/// caps, what a node must report for each activity, and the pool when the server can say. The words,
/// the defaults, the ceilings and the limits come from the model itself. A host-side value: it never
/// travels.
/// </summary>
public sealed class ProofCapabilitiesData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCapabilitiesData other)
            return false;

        return Controller.Is(other.Controller)
               && Model.Is(other.Model)
               && Profile.Is(other.Profile)
               && Kernels.Is(other.Kernels)
               && Caps.Is(other.Caps)
               && Nodes.Is(other.Nodes)
               && Pool.Check(other.Pool);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCapabilitiesData Clone()
    {
        return new ProofCapabilitiesData
        {
            Controller = Controller,
            Model = Model,
            Profile = Profile.Clone(),
            Kernels = [.. Kernels.Select(item => item.Clone())],
            Caps = Caps.Clone(),
            Nodes = [.. Nodes.Select(item => item.Clone())],
            Pool = Pool?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The controller's version.</summary>
    [ToString]
    public string Controller { get; set; } = "";

    /// <summary>The model package's version.</summary>
    [ToString]
    public string Model { get; set; } = "";

    /// <summary>The pinned <c>check</c> profile.</summary>
    public ProofProfileData Profile { get; set; } = new();

    /// <summary>The kernels, with the verification each runs in and its threads.</summary>
    public List<ProofKernelData> Kernels { get; set; } = [];

    /// <summary>The rule of the caps.</summary>
    public ProofCapsRuleData Caps { get; set; } = new();

    /// <summary>What a node must report, by activity.</summary>
    public List<ProofNodeNeedData> Nodes { get; set; } = [];

    /// <summary>The pool, when the server can say; null otherwise.</summary>
    public ProofPoolData? Pool { get; set; }

    #endregion
}
