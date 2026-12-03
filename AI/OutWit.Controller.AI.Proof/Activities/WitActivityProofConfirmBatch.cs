using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// A package of confirmations: the exports other machines' checks returned, each judged by the
/// toolchain's comparator against its challenge's export, which replays the proof in Lean's kernel. The
/// activity is given a reference (<c>ProofBatch</c>, its <c>Verification</c> <c>confirm</c>) whose entries
/// name the exports' blobs, and returns the reference to a blob of rows (<c>ProofResultBatch</c>). It needs
/// the toolchain and no library, and the memory of two exports: a machine too small to check proofs
/// confirms them.
/// </summary>
[Activity("Proof.ConfirmBatch")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.TOOLCHAIN_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofConfirmBatch : WitActivityFunction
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
        if (modelBase is not WitActivityProofConfirmBatch activity)
            return false;

        return base.Is(activity, tolerance)
               && Package.Check(activity.Package);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofConfirmBatch InnerClone()
    {
        return new WitActivityProofConfirmBatch
        {
            Package = Package?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Package' argument of the activity: a <c>ProofBatch</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Package { get; init; }

    #endregion
}
