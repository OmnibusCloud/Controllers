using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: what an item set and a run's options come to before anything is sent to a machine
/// (<c>ProofPreflight</c>): the set counted as a run reads it, the options checked and stated as numbers,
/// the packages a run would make, the nominal bound of the items' budgets and what a run moves. One pass
/// over the set, no text kept. Given a <c>replay</c>'s manifest, challenge, project and options
/// (<c>ProofReplayPreflight</c>), the host's bounded checks of a replay: the manifest, the blob's size and digest, the
/// export's first line, the challenge, the options and the caps; the export is never parsed.
/// </summary>
[Activity("Proof.Preflight")]
[MemoryPackable]
public sealed partial class WitActivityProofPreflight : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Items, Manifest, Challenge, Project, Options }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofPreflight activity)
            return false;

        return base.Is(activity, tolerance)
               && Items.Check(activity.Items)
               && Options.Check(activity.Options)
               && Manifest.Check(activity.Manifest)
               && Challenge.Check(activity.Challenge)
               && Project.Check(activity.Project);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofPreflight InnerClone()
    {
        return new WitActivityProofPreflight
        {
            Items = Items?.Clone() as IWitReference,
            Options = Options?.Clone() as IWitReference,
            Manifest = Manifest?.Clone() as IWitReference,
            Challenge = Challenge?.Clone() as IWitReference,
            Project = Project?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Items' argument of the activity: the item set: a <c>Blob</c> of JSON lines.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Items { get; init; }

    /// <summary>Reference to the 'Options' argument of the activity: the run's options: a <c>ProofCheckOptions</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Options { get; init; }

    /// <summary>The 'Manifest' argument of a <c>replay</c>: the submitter's manifest, a <c>Blob</c> of <c>proof-replay-manifest/1</c>; null for a <c>check</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Manifest { get; init; }

    /// <summary>The 'Challenge' argument of a <c>replay</c>: the trusted statement, a <c>Blob</c> of <c>proof-challenge/1</c>; null for a <c>check</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Challenge { get; init; }

    /// <summary>The 'Project' argument of a <c>replay</c>: the export or the archive of compiled files, a <c>Blob</c>; null for a <c>check</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Project { get; init; }

    #endregion
}
