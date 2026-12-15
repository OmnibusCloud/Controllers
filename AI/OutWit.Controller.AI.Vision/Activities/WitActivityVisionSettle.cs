using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: every annotations blob and every images archive of the four fan-outs is read and held to what
/// Render writes, every result taken, refused with its word or counted as a node's fault, every chunk settled by
/// its copies (bit for bit, or within the tolerance), its archive chosen, and the run's ledger written as a blob,
/// which every document is written from, with the samples the template's inventory sets where the options
/// leave them to the scene. A script of Vision.Scripts 1.0.0 names ten arguments: its recheck round is read as one
/// that sent nothing, and its samples stay as asked.
/// </summary>
[Activity("Vision.Settle")]
[MemoryPackable]
public sealed partial class WitActivityVisionSettle : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Blend, Manifest, Options, Chunks, Answers, Repairs, Repaired, Rechecks, Rechecked, Disputes, Settled, Rate, Inventory }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionSettle activity)
            return false;

        return base.Is(activity, tolerance)
               && Blend.Check(activity.Blend)
               && Manifest.Check(activity.Manifest)
               && Options.Check(activity.Options)
               && Chunks.Check(activity.Chunks)
               && Answers.Check(activity.Answers)
               && Repairs.Check(activity.Repairs)
               && Repaired.Check(activity.Repaired)
               && Rechecks.Check(activity.Rechecks)
               && Rechecked.Check(activity.Rechecked)
               && Inventory.Check(activity.Inventory)
               && Disputes.Check(activity.Disputes)
               && Settled.Check(activity.Settled)
               && Rate.Check(activity.Rate);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionSettle InnerClone()
    {
        return new WitActivityVisionSettle
        {
            Blend = Blend?.Clone() as IWitReference,
            Manifest = Manifest?.Clone() as IWitReference,
            Options = Options?.Clone() as IWitReference,
            Chunks = Chunks?.Clone() as IWitReference,
            Answers = Answers?.Clone() as IWitReference,
            Repairs = Repairs?.Clone() as IWitReference,
            Repaired = Repaired?.Clone() as IWitReference,
            Rechecks = Rechecks?.Clone() as IWitReference,
            Rechecked = Rechecked?.Clone() as IWitReference,
            Inventory = Inventory?.Clone() as IWitReference,
            Disputes = Disputes?.Clone() as IWitReference,
            Settled = Settled?.Clone() as IWitReference,
            Rate = Rate?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Blend' argument of the activity: the template's packed <c>.blend</c>, as <c>Render.BuildBlendFromRefs</c> gave it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Blend { get; init; }

    /// <summary>Reference to the 'Manifest' argument of the activity: the manifest's blob.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Manifest { get; init; }

    /// <summary>Reference to the 'Options' argument of the activity: the run's options.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Options { get; init; }

    /// <summary>Reference to the 'Chunks' argument of the activity: the chunks the main fan-out sent.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Chunks { get; init; }

    /// <summary>Reference to the 'Answers' argument of the activity: what it returned.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Answers { get; init; }

    /// <summary>Reference to the 'Repairs' argument of the activity: the chunks the repair round sent.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Repairs { get; init; }

    /// <summary>Reference to the 'Repaired' argument of the activity: what it returned.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Repaired { get; init; }

    /// <summary>Reference to the 'Disputes' argument of the activity: the chunks the dispute round sent.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Disputes { get; init; }

    /// <summary>Reference to the 'Settled' argument of the activity: what it returned.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Settled { get; init; }

    /// <summary>Reference to the 'Rate' argument of the activity: the sampling rate the main fan-out ran under.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Rate { get; init; }

    /// <summary>Reference to the 'Rechecks' argument of the activity: the chunks the recheck round sent; null for a script without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Rechecks { get; init; }

    /// <summary>Reference to the 'Rechecked' argument of the activity: what it returned; null for a script without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Rechecked { get; init; }

    /// <summary>Reference to the 'Inventory' argument of the activity: the template's inventory as <c>Render.ValidateBlend</c> wrote it; null for a script without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Inventory { get; init; }

    #endregion
}
