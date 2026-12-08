using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// The export a node makes from a project's compiled files, judged without a kernel: the archive fetched and held to its
/// manifest, unpacked taking only the files the manifest lists, each held to its digest before Lean reads it; the
/// revision's <c>leanexport</c> of the solution module with the theorems, the permitted axioms and the targets the
/// comparator exports; the structural pre-check of the export; and the comparator's own statement check and axiom audit,
/// alone, against the challenge's export. The activity is given a <c>ProofCompiledPackage</c> and returns a
/// <c>ProofCompiledExport</c>: the export as a blob, its digests, the pre-check's verdict, the check's outcome, message
/// and axioms, and what each step cost. A file Lean cannot load is <c>load_error</c>, never a rejection.
/// </summary>
[Activity("Proof.ExportCompiled")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.PROFILE_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofExportCompiled : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The reference it is given.</returns>
    protected override string InnerString()
    {
        return $"{Package}";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofExportCompiled activity)
            return false;

        return base.Is(activity, tolerance)
               && Package.Check(activity.Package);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofExportCompiled InnerClone()
    {
        return new WitActivityProofExportCompiled
        {
            Package = Package?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Package' argument of the activity: a <c>ProofCompiledPackage</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Package { get; init; }

    #endregion
}
