using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Activities;

/// <summary>
/// Renders a chunk of frames (a <c>RenderTaskBatch</c> of <c>Render.SplitBatched</c>) in Cycles, on the node's
/// GPU when it has one (else the CPU, where a GPU that fails ends too), in one Blender process, and labels it on
/// the node from the object index of its own multilayer EXR: returns a <c>RenderAnnotatedBatch</c> naming two
/// blobs, the archive of the beauty PNGs and the <c>render-annotations/1</c> rows (each object's box, pixel count
/// and COCO RLE mask), with the chunk's label digest. The EXR never leaves the node, and the result does not say
/// what rendered it. Allocated by a benchmark of its own: a whole chunk, rendered and labelled.
/// </summary>
[Activity("Render.FrameBatch.Annotated")]
[CanRunInParallelOnClientAttribute(false)]
[RequiresOs(Platform = "Windows,Linux,OSX")]
[RequiresResources(MinRamMb = 4096, MinTempStorageMb = 10240, RequiresLocalAccess = true)]
[MemoryPackable]
public sealed partial class WitActivityRenderFrameBatchAnnotated : WitActivityFunction, IRenderFrameActivity
{
    [MemoryPackOrder(0)]
    [MemoryPackAllowSerialize]
    public IWitParameter? Task { get; init; }

    protected override string InnerString() => $"Render.FrameBatch.Annotated({Task})";

    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityRenderFrameBatchAnnotated other)
            return false;

        return base.Is(modelBase, tolerance) && Task.Check(other.Task);
    }

    protected override WitActivityRenderFrameBatchAnnotated InnerClone()
    {
        return new WitActivityRenderFrameBatchAnnotated { Task = Task?.Clone() as IWitParameter };
    }
}
