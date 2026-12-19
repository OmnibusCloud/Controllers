using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: settles a <c>replay</c> whose every round is in and writes its certificate, report, integrity document and
/// provenance, held to each other; gives the run's ledger, which names them and nothing else.
/// </summary>
[Activity("Proof.Certify")]
[MemoryPackable]
public sealed partial class WitActivityProofCertify : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofCertify activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofCertify InnerClone()
    {
        return new WitActivityProofCertify
        {
            Run = Run?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    #endregion
}
