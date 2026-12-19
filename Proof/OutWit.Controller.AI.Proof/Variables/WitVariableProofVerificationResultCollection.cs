using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Collections;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Collections;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Variables;

/// <summary>
/// Collection of the results of packages of the full stage: the output of a Grid.ForEach over <c>Proof.Compare</c> and
/// <c>Proof.Kernel</c>. It asks Grid which package each result was returned for (<see cref="OnGridAnswer"/>).
/// </summary>
[Variable("ProofVerificationResultCollection")]
[MemoryPackable]
public sealed partial class WitVariableProofVerificationResultCollection : WitCollection<ProofVerificationResultData?>, IWitVariableFactory<WitVariableProofVerificationResultCollection>
{
    #region Constructors

    /// <summary>Creates the collection under a name, empty.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    public WitVariableProofVerificationResultCollection(string name)
        : base(name)
    {
    }

    /// <summary>Creates the collection under a name with its items.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <param name="value">The items.</param>
    [MemoryPackConstructor]
    public WitVariableProofVerificationResultCollection(string name, IReadOnlyList<ProofVerificationResultData?> value)
        : base(name, value)
    {
    }

    #endregion

    #region Grid

    /// <summary>
    /// What Grid (1.4.0 and later) tells the return collection of a <c>Grid.ForEach</c>, once for every value it
    /// keeps and before the value joins the results: the item of the call's collection the task was made of, and
    /// the value the node returned for it, both the very objects. The host remembers which package each result came
    /// back for (<see cref="ProofReplayBindings"/>). It never throws and may be called from several threads.
    /// </summary>
    /// <param name="item">The item the task was made of; null or of another type for a call over something else.</param>
    /// <param name="value">The value the node returned for the task.</param>
    public void OnGridAnswer(object? item, object? value)
    {
        ProofReplayBindings.Bind(item, value);
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitVariableProofVerificationResultCollection variable)
            return false;

        return base.Is(modelBase, tolerance)
               && GetValue().Is(variable.GetValue());
    }

    /// <summary>Deep copy of the collection.</summary>
    /// <returns>The copy.</returns>
    public override WitVariableProofVerificationResultCollection Clone()
    {
        return new WitVariableProofVerificationResultCollection(Name, GetValue()?.Select(item => item?.Clone()).ToArray() ?? []);
    }

    #endregion

    #region IWitVariableFactory

    /// <summary>Creates a collection of this type under a name.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <returns>The new collection.</returns>
    public static WitVariableProofVerificationResultCollection Create(string name)
    {
        return new WitVariableProofVerificationResultCollection(name);
    }

    #endregion
}
