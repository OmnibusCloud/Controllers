using System.Text.Json.Serialization;
using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The options of a run. A number that is 0 means "not set": the scene's resolution and
/// samples, the batch size by the number of frames (<see cref="VisionOptionsRules"/> holds the defaults
/// and the ranges). The frame range has no default. The one exception is <see cref="SamplingRate"/>: a
/// new instance holds the default rate there. Everything else that reaches Render is pinned by Vision
/// and Render, not offered: Cycles on the node's GPU when it has one, else on its CPU, a multilayer EXR
/// of half floats with ZIP, the object index, every stamp off, the PNG 8-bit RGB.
/// <para>
/// Published into the platform's job document vocabulary as <c>vision.options@1</c>: an application
/// that is not .NET sends the options of a run as a document of this type, each member by its name in
/// camel case, a member left out at its default. A member the options do not have is refused there,
/// never passed over: passed over, it would leave its option at the default without a word.
/// </para>
/// </summary>
[JobDocumentContract("vision.options@1")]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionOptionsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionOptionsData other)
            return false;

        return FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && ResolutionX.Is(other.ResolutionX)
               && ResolutionY.Is(other.ResolutionY)
               && Samples.Is(other.Samples)
               && Denoise.Is(other.Denoise)
               && SamplingRate.Is(other.SamplingRate, tolerance)
               && BatchSize.Is(other.BatchSize)
               && Preview.Is(other.Preview);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionOptionsData Clone()
    {
        return new VisionOptionsData
        {
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            ResolutionX = ResolutionX,
            ResolutionY = ResolutionY,
            Samples = Samples,
            Denoise = Denoise,
            SamplingRate = SamplingRate,
            BatchSize = BatchSize,
            Preview = Preview
        };
    }

    #endregion

    #region Properties

    /// <summary><c>firstFrame</c>: the first sample, 1 or more. Sample <c>i</c> is frame <c>i</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int FirstFrame { get; set; }

    /// <summary><c>lastFrame</c>: the last sample; at most 100,000 frames a run.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int LastFrame { get; set; }

    /// <summary><c>resolutionX</c>: the width; 0 = the scene's. Set with <see cref="ResolutionY"/>, their product at most 1,048,576.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int ResolutionX { get; set; }

    /// <summary><c>resolutionY</c>: the height; 0 = the scene's.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int ResolutionY { get; set; }

    /// <summary><c>samples</c>: Cycles' samples, 1..4,096; 0 = the scene's.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Samples { get; set; }

    /// <summary><c>denoise</c>: whether Cycles denoises; Render sets the denoiser explicitly either way. The labels do not depend on it.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public bool Denoise { get; set; }

    /// <summary>
    /// <c>samplingRate</c>: the share of chunks rendered twice, on two machines, 0.02..1. A new instance
    /// holds the default; the preview renders no copies whatever this says.
    /// </summary>
    [ToString]
    [MemoryPackOrder(6)]
    public double SamplingRate { get; set; } = VisionOptionsRules.DEFAULT_SAMPLING_RATE;

    /// <summary><c>batchSize</c>: frames a chunk, and so a shard, 32..64; 0 = 64 for a run of 6,400 frames or more, 32 below. The preview's chunks are 8 frames.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int BatchSize { get; set; }

    /// <summary>
    /// <c>preview</c>: whether the options are a preview's, as <c>Vision.Preview</c> makes them: at most 32 frames in
    /// chunks of 8, with a sampling rate of 0 (no copies). Every activity takes a preview by this flag, and holds a
    /// preview's options to that shape; a dataset's options never carry the preview's chunks of 8.
    /// </summary>
    [ToString]
    [MemoryPackOrder(8)]
    public bool Preview { get; set; }

    #endregion
}
