using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Reports what the Proof controller of the process that evaluates it carries and can do
/// (<c>ProofRuntimeDiagnostics</c>): its version, the toolchains and profiles it holds, the machine's memory,
/// commit and free disk, and how many Lean processes a check runs at once and why. On a host it describes
/// the host, inside <c>Grid.ForEach</c> a node. Nothing in it names the machine.
/// </summary>
[Activity("Proof.RuntimeDiagnostics")]
[MemoryPackable]
public sealed partial class WitActivityProofRuntimeDiagnostics : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>Its name.</returns>
    protected override string InnerString()
    {
        return "Proof.RuntimeDiagnostics";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        return modelBase is WitActivityProofRuntimeDiagnostics activity && base.Is(activity, tolerance);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofRuntimeDiagnostics InnerClone()
    {
        return new WitActivityProofRuntimeDiagnostics();
    }

    #endregion
}
