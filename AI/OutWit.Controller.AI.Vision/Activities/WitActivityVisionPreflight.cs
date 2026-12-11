using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: what a template, its manifest and a run's options come to before anything is rendered: the
/// template's inventory as <c>Render.ValidateBlend</c> reports it (a JSON text), the manifest (a blob) and the
/// options, held to the template rules, the manifest's and the options' ranges, each refusal with its word
/// (<c>vision.preflight@1</c>).
/// </summary>
[Activity("Vision.Preflight")]
[MemoryPackable]
public sealed partial class WitActivityVisionPreflight : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Inventory, Manifest, Options }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionPreflight activity)
            return false;

        return base.Is(activity, tolerance)
               && Inventory.Check(activity.Inventory)
               && Manifest.Check(activity.Manifest)
               && Options.Check(activity.Options);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionPreflight InnerClone()
    {
        return new WitActivityVisionPreflight
        {
            Inventory = Inventory?.Clone() as IWitReference,
            Manifest = Manifest?.Clone() as IWitReference,
            Options = Options?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Inventory' argument of the activity: the scene's inventory, the text <c>Render.ValidateBlend</c> returns.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Inventory { get; init; }

    /// <summary>Reference to the 'Manifest' argument of the activity: the manifest's blob (<c>vision-manifest/1</c>).</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Manifest { get; init; }

    /// <summary>Reference to the 'Options' argument of the activity: the run's options: a <c>VisionOptions</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Options { get; init; }

    #endregion
}
