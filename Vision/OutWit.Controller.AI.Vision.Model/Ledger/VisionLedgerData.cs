using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// A settled run: the blob <c>Vision.Settle</c> writes and every document is written from
/// (<see cref="Writing.VisionDocuments"/>). The manifest and the options as resolved, the Render options
/// the run sent, the frames' resolution, every chunk as the settlement left it (its results, its
/// settlement, the answer the dataset takes, its frames), every fan-out in numbers, the results refused
/// and the nodes' faults by word, the binding and the sampling, the versions and the inputs' digests.
/// No member names a machine, a user, a folder, a ticket or a time of a machine.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerData other)
            return false;

        return Manifest.Is(other.Manifest)
               && Options.Is(other.Options, tolerance)
               && RenderOptions.Is(other.RenderOptions)
               && Width.Is(other.Width)
               && Height.Is(other.Height)
               && Sampling.Is(other.Sampling)
               && Binding.Is(other.Binding)
               && ResultsBound.Is(other.ResultsBound)
               && ResultsUnbound.Is(other.ResultsUnbound)
               && Rejected.Is(other.Rejected)
               && NodeFaults.Is(other.NodeFaults)
               && Chunks.Is(other.Chunks)
               && FanOuts.Is(other.FanOuts)
               && Versions.Is(other.Versions)
               && TemplateSha256.Is(other.TemplateSha256)
               && ManifestSha256.Is(other.ManifestSha256)
               && SceneSamples.Is(other.SceneSamples);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerData Clone()
    {
        return new VisionLedgerData
        {
            Manifest = Manifest.Clone(),
            Options = Options.Clone(),
            RenderOptions = (RenderOptionsData)RenderOptions.Clone(),
            Width = Width,
            Height = Height,
            Sampling = Sampling,
            Binding = Binding,
            ResultsBound = ResultsBound,
            ResultsUnbound = ResultsUnbound,
            Rejected = [.. Rejected.Select(item => item.Clone())],
            NodeFaults = [.. NodeFaults.Select(item => item.Clone())],
            Chunks = [.. Chunks.Select(item => item.Clone())],
            FanOuts = [.. FanOuts.Select(item => item.Clone())],
            Versions = Versions.Clone(),
            TemplateSha256 = TemplateSha256,
            ManifestSha256 = ManifestSha256,
            SceneSamples = SceneSamples
        };
    }

    #endregion

    #region Properties

    /// <summary>The manifest, as read.</summary>
    [MemoryPackOrder(0)]
    public VisionManifestData Manifest { get; set; } = new();

    /// <summary>The options as the run used them (<see cref="VisionOptionsRules.Resolve"/>).</summary>
    [MemoryPackOrder(1)]
    public VisionOptionsData Options { get; set; } = new();

    /// <summary>The Render options the run sent with every chunk (<c>Vision.RenderOptions</c>).</summary>
    [MemoryPackOrder(2)]
    public RenderOptionsData RenderOptions { get; set; } = new();

    /// <summary>The frames' width as the rows have it; 0 when no row was taken.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Width { get; set; }

    /// <summary>The frames' height as the rows have it; 0 when no row was taken.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Height { get; set; }

    /// <summary>Whether the sampling that was asked for happened: one of <see cref="VisionRunWords.SAMPLINGS"/>.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Sampling { get; set; } = "";

    /// <summary>Whether the platform told the host which chunk each result answers: one of <see cref="VisionRunWords.BINDINGS"/>.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string Binding { get; set; } = "";

    /// <summary>The results that came back bound, every round, taken or not.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int ResultsBound { get; set; }

    /// <summary>The results that came back unbound, every round, taken or not.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int ResultsUnbound { get; set; }

    /// <summary>The results the host refused, every round, by every word of <see cref="VisionRunWords.REJECTED"/>.</summary>
    [MemoryPackOrder(9)]
    public List<VisionCountData> Rejected { get; set; } = [];

    /// <summary>The results that were a node's fault, every round, by every word of Render's <c>RenderAnnotatedFault.All</c>.</summary>
    [MemoryPackOrder(10)]
    public List<VisionCountData> NodeFaults { get; set; } = [];

    /// <summary>Every chunk of the plan, in frame order.</summary>
    [MemoryPackOrder(11)]
    public List<VisionLedgerChunkData> Chunks { get; set; } = [];

    /// <summary>Every fan-out the script ran, in the order they ran.</summary>
    [MemoryPackOrder(12)]
    public List<VisionLedgerFanOutData> FanOuts { get; set; } = [];

    /// <summary>The versions the server ran with.</summary>
    [MemoryPackOrder(13)]
    public VisionLedgerVersionsData Versions { get; set; } = new();

    /// <summary>The SHA-256 of the template's packed <c>.blend</c>, lowercase hex.</summary>
    [MemoryPackOrder(14)]
    public string TemplateSha256 { get; set; } = "";

    /// <summary>The SHA-256 of the manifest's bytes, lowercase hex.</summary>
    [MemoryPackOrder(15)]
    public string ManifestSha256 { get; set; } = "";

    /// <summary>
    /// The Cycles samples the scene sets, as the template's inventory says them, when the options leave the samples to
    /// the scene (0); 0 when the options set them or the run did not read the inventory. Added in 1.0.1: a ledger of
    /// 1.0.0 has 0.
    /// </summary>
    [ToString]
    [MemoryPackOrder(16)]
    public int SceneSamples { get; set; }

    #endregion
}
