using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// What a template, its manifest and a run's options come to before anything renders
/// (<c>Vision.Preflight</c>): the template as its inventory shows it (the engine, the rendered view
/// layers, the objects counted by <c>pass_index</c> and never named, the drivers that are not simple
/// expressions), the manifest against it (its counts, the entries no object uses, the indices it does
/// not map), the options as resolved, the frames, chunks and shards, the copies the sampling asks for,
/// and the upper bound of the images' bytes (a bound, never an estimate: no render time is predicted).
/// Every refusal and warning is a word with a fixed sentence.
/// <para>
/// Published into the platform's job document vocabulary as <c>vision.preflight@1</c>: an application
/// that is not .NET reads a preflight as a document of this type.
/// </para>
/// </summary>
[JobDocumentContract("vision.preflight@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionPreflightData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionPreflightData other)
            return false;

        return Runnable.Is(other.Runnable)
               && Refusals.Is(other.Refusals)
               && Warnings.Is(other.Warnings)
               && Engine.Is(other.Engine)
               && ViewLayers.Is(other.ViewLayers)
               && Inventory.Is(other.Inventory)
               && ScriptedDrivers.Is(other.ScriptedDrivers)
               && ManifestWord.Is(other.ManifestWord)
               && Categories.Is(other.Categories)
               && Instances.Is(other.Instances)
               && InstancesUnused.Is(other.InstancesUnused)
               && CategoriesUnused.Is(other.CategoriesUnused)
               && IndicesUnmapped.Is(other.IndicesUnmapped)
               && Options.Is(other.Options, tolerance)
               && Frames.Is(other.Frames)
               && Chunks.Is(other.Chunks)
               && CopiesExpected.Is(other.CopiesExpected)
               && BytesUpperBound.Is(other.BytesUpperBound);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionPreflightData Clone()
    {
        return new VisionPreflightData
        {
            Runnable = Runnable,
            Refusals = [.. Refusals.Select(item => item.Clone())],
            Warnings = [.. Warnings.Select(item => item.Clone())],
            Engine = Engine,
            ViewLayers = [.. ViewLayers],
            Inventory = [.. Inventory.Select(item => item.Clone())],
            ScriptedDrivers = [.. ScriptedDrivers],
            ManifestWord = ManifestWord,
            Categories = Categories,
            Instances = Instances,
            InstancesUnused = [.. InstancesUnused],
            CategoriesUnused = [.. CategoriesUnused],
            IndicesUnmapped = [.. IndicesUnmapped],
            Options = Options.Clone(),
            Frames = Frames,
            Chunks = Chunks,
            CopiesExpected = CopiesExpected,
            BytesUpperBound = BytesUpperBound
        };
    }

    #endregion

    #region Properties

    /// <summary>Whether the run can start: no refusal.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public bool Runnable { get; set; }

    /// <summary>Why it cannot, each a word of <see cref="VisionPreflightWords.REFUSALS"/>, in that list's order.</summary>
    [MemoryPackOrder(1)]
    public List<VisionRefusalData> Refusals { get; set; } = [];

    /// <summary>What the author should know, each a word of <see cref="VisionPreflightWords.WARNINGS"/>.</summary>
    [MemoryPackOrder(2)]
    public List<VisionRefusalData> Warnings { get; set; } = [];

    /// <summary>The scene's engine as Blender names it (<c>CYCLES</c>); empty when the inventory does not say.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Engine { get; set; } = "";

    /// <summary>The view layers the scene renders, by name.</summary>
    [MemoryPackOrder(4)]
    public List<string> ViewLayers { get; set; } = [];

    /// <summary>The objects with a non-zero <c>pass_index</c>, counted by it, ascending.</summary>
    [MemoryPackOrder(5)]
    public List<VisionInventoryEntryData> Inventory { get; set; } = [];

    /// <summary>The data paths of the drivers that are not simple expressions.</summary>
    [MemoryPackOrder(6)]
    public List<string> ScriptedDrivers { get; set; } = [];

    /// <summary>The manifest reader's word when the manifest is refused (<see cref="VisionManifestWords"/>); empty when it is taken.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public string ManifestWord { get; set; } = "";

    /// <summary>The manifest's categories.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int Categories { get; set; }

    /// <summary>The manifest's instances.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public int Instances { get; set; }

    /// <summary>The <c>pass_index</c> of every instance of the manifest no object carries, ascending.</summary>
    [MemoryPackOrder(10)]
    public List<int> InstancesUnused { get; set; } = [];

    /// <summary>The id of every category no instance names, ascending.</summary>
    [MemoryPackOrder(11)]
    public List<int> CategoriesUnused { get; set; } = [];

    /// <summary>Every non-zero <c>pass_index</c> of the inventory the manifest does not list, ascending.</summary>
    [MemoryPackOrder(12)]
    public List<int> IndicesUnmapped { get; set; } = [];

    /// <summary>
    /// The options as the run would use them (<c>VisionOptionsRules.Resolve</c>), with the scene's resolution and samples
    /// where the options leave them to the scene and the inventory says the scene's.
    /// </summary>
    [MemoryPackOrder(13)]
    public VisionOptionsData Options { get; set; } = new();

    /// <summary>The frames, one sample each.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public int Frames { get; set; }

    /// <summary>The chunks the frames are cut into; a chunk is a shard.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    public int Chunks { get; set; }

    /// <summary>The chunks the sampling rate asks to be rendered twice: chunks × rate, rounded up.</summary>
    [ToString]
    [MemoryPackOrder(16)]
    public int CopiesExpected { get; set; }

    /// <summary>The upper bound of the images' bytes (<c>VisionOptionsRules.BytesUpperBound</c>).</summary>
    [ToString]
    [MemoryPackOrder(17)]
    public long BytesUpperBound { get; set; }

    #endregion
}
