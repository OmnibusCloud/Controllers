using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The pool as the server can say it, in totals: the nodes that run the controller, those that hold
/// each profile, and those with each class of cap free, when it knows how much of them is free. Never a node.
/// </summary>
public sealed class ProofPoolData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofPoolData other)
            return false;

        return Nodes.Is(other.Nodes)
               && WithProfile.Is(other.WithProfile)
               && WithCapFree.Is(other.WithCapFree);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofPoolData Clone()
    {
        return new ProofPoolData
        {
            Nodes = Nodes,
            WithProfile = [.. WithProfile.Select(item => item.Clone())],
            WithCapFree = WithCapFree?.Select(item => item.Clone()).ToList()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>nodes</c>: the nodes that run Proof.</summary>
    [ToString]
    public int Nodes { get; set; }

    /// <summary><c>with_profile</c>: the nodes by the profile they hold.</summary>
    public List<ProofCountData> WithProfile { get; set; } = [];

    /// <summary>
    /// <c>with_cap_free</c>: the nodes by the class of cap they have free (<c>kit</c>, <c>large</c>); null when the
    /// server does not know, which is not the same as none.
    /// </summary>
    public List<ProofCountData>? WithCapFree { get; set; }

    #endregion
}
