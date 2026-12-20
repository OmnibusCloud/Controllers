using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: the Render options a run sends with every chunk: Cycles, a multilayer EXR of half floats with the
/// object index pass, and the run's resolution, samples, denoiser and chunk size. The manifest and the options are
/// held first, and, for a call that gives them, the template by its inventory and the scene it came in: a run they
/// refuse sends nothing.
/// </summary>
[Activity("Vision.RenderOptions")]
[MemoryPackable]
public sealed partial class WitActivityVisionRenderOptions : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Manifest, Options, Inventory, Scene }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionRenderOptions activity)
            return false;

        return base.Is(activity, tolerance)
               && Manifest.Check(activity.Manifest)
               && Options.Check(activity.Options)
               && Inventory.Check(activity.Inventory)
               && Scene.Check(activity.Scene);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionRenderOptions InnerClone()
    {
        return new WitActivityVisionRenderOptions
        {
            Manifest = Manifest?.Clone() as IWitReference,
            Options = Options?.Clone() as IWitReference,
            Inventory = Inventory?.Clone() as IWitReference,
            Scene = Scene?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Manifest' argument of the activity: the manifest's blob (<c>vision-manifest/1</c>).</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Manifest { get; init; }

    /// <summary>Reference to the 'Options' argument of the activity: the run's options: a <c>VisionOptions</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Options { get; init; }

    /// <summary>Reference to the 'Inventory' argument of the activity: the template's inventory, the text <c>Render.ValidateBlend</c> returns; null for a call without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Inventory { get; init; }

    /// <summary>Reference to the 'Scene' argument of the activity: the <c>RenderSceneRef</c> the template came in; null for a call without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Scene { get; init; }

    #endregion
}
