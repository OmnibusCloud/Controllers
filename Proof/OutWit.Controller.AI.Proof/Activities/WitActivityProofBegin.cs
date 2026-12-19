using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: begins a <c>check</c> run or a <c>replay</c>. It gives the run's ledger, a blob the run's other
/// activities on the server read and write anew: the item set (or a replay's manifest, challenge and project), the
/// options with their defaults filled in, and later what every fan-out came to. A <c>check</c> takes the set and the
/// options; a <c>replay</c> the manifest, the challenge, the project and the options, and its bounded preflight runs
/// here. What a run is refused for ends the job here with the reason.
/// </summary>
[Activity("Proof.Begin")]
[MemoryPackable]
public sealed partial class WitActivityProofBegin : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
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
        if (modelBase is not WitActivityProofBegin activity)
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
    protected override WitActivityProofBegin InnerClone()
    {
        return new WitActivityProofBegin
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

    /// <summary>The 'Items' argument: the item set, a <c>Blob</c> of JSON lines.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Items { get; init; }

    /// <summary>The 'Options' argument: the run's options, a <c>ProofCheckOptions</c>.</summary>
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
