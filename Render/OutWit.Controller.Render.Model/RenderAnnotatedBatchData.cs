using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.Render.Model;

/// <summary>
/// The result of one <c>Render.FrameBatch.Annotated</c>: a chunk of frames rendered in Cycles, labelled on
/// the node from the object index of its own multilayer EXR, and returned as two blobs, the archive of the
/// beauty PNGs and the <c>render-annotations/1</c> rows, each named by its id and its SHA-256. The EXR never
/// leaves the node. A node fault (<see cref="Fault"/>, one of <see cref="RenderAnnotatedFault"/>'s words)
/// comes with no blobs and no rows.
/// </summary>
[JobDocumentContract("render.annotatedBatch@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order — append new members at the END only.
public partial class RenderAnnotatedBatchData : ModelBase
{
    #region ModelBase

    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not RenderAnnotatedBatchData other)
            return false;

        return SceneBlobId.Is(other.SceneBlobId)
               && FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && TaskIndex.Is(other.TaskIndex)
               && ImagesBlobId.Is(other.ImagesBlobId)
               && ImagesSha256.Is(other.ImagesSha256)
               && AnnotationsBlobId.Is(other.AnnotationsBlobId)
               && AnnotationsSha256.Is(other.AnnotationsSha256)
               && LabelDigest.Is(other.LabelDigest)
               && Frames.Is(other.Frames)
               && Fault.Is(other.Fault)
               && BlenderVersion.Is(other.BlenderVersion)
               && ReaderVersion.Is(other.ReaderVersion);
    }

    public override RenderAnnotatedBatchData Clone()
    {
        return new RenderAnnotatedBatchData
        {
            SceneBlobId = SceneBlobId,
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            TaskIndex = TaskIndex,
            ImagesBlobId = ImagesBlobId,
            ImagesSha256 = ImagesSha256,
            AnnotationsBlobId = AnnotationsBlobId,
            AnnotationsSha256 = AnnotationsSha256,
            LabelDigest = LabelDigest,
            Frames = Frames,
            Fault = Fault,
            BlenderVersion = BlenderVersion,
            ReaderVersion = ReaderVersion
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// The task's scene, echoed.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public Guid SceneBlobId { get; set; }

    /// <summary>
    /// The chunk's first frame.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int FirstFrame { get; set; }

    /// <summary>
    /// The chunk's last frame.
    /// </summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int LastFrame { get; set; }

    /// <summary>
    /// The task index of the chunk's first task, as <c>RenderResultData.Index</c> carries a task's.
    /// </summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int TaskIndex { get; set; }

    /// <summary>
    /// The archive of the beauty PNGs: a stored zip, entries <c>images/frame_&lt;9 digits&gt;.png</c> in
    /// frame order; <see cref="Guid.Empty"/> with a fault.
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public Guid ImagesBlobId { get; set; }

    /// <summary>
    /// The SHA-256 of the archive's bytes, lowercase hex; empty with a fault.
    /// </summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string ImagesSha256 { get; set; } = string.Empty;

    /// <summary>
    /// The <c>render-annotations/1</c> blob: JSON lines, one a frame, in frame order; <see cref="Guid.Empty"/>
    /// with a fault.
    /// </summary>
    [ToString]
    [MemoryPackOrder(6)]
    public Guid AnnotationsBlobId { get; set; }

    /// <summary>
    /// The SHA-256 of the annotations blob's bytes, lowercase hex; empty with a fault.
    /// </summary>
    [ToString]
    [MemoryPackOrder(7)]
    public string AnnotationsSha256 { get; set; } = string.Empty;

    /// <summary>
    /// The package's label digest, lowercase hex: the SHA-256 of the rows' label digests, one a line, in
    /// frame order. A reader recomputes it from the rows; empty with a fault.
    /// </summary>
    [ToString]
    [MemoryPackOrder(8)]
    public string LabelDigest { get; set; } = string.Empty;

    /// <summary>
    /// The rows written: one a frame of the chunk; 0 with a fault.
    /// </summary>
    [ToString]
    [MemoryPackOrder(9)]
    public int Frames { get; set; }

    /// <summary>
    /// A node fault, one of <see cref="RenderAnnotatedFault"/>'s words; empty when none.
    /// </summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string Fault { get; set; } = string.Empty;

    /// <summary>
    /// The version of the Blender that rendered the chunk (<c>Blender 5.1.0</c>); empty when none ran.
    /// </summary>
    [ToString]
    [MemoryPackOrder(11)]
    public string BlenderVersion { get; set; } = string.Empty;

    /// <summary>
    /// The EXR reader that read the frames (<c>TinyEXR.NET 1.3.0</c>).
    /// </summary>
    [ToString]
    [MemoryPackOrder(12)]
    public string ReaderVersion { get; set; } = string.Empty;

    #endregion
}
