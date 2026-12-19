using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// What tells a chunk of a plan apart, and what a result names of the chunk it answers: the scene, the index
/// of the chunk's first task, and its first and last frame. <c>Render.SplitBatched</c> numbers the tasks of a
/// plan from 0 in frame order, so no two chunks of a plan share a key.
/// </summary>
/// <param name="Scene">The scene's blob.</param>
/// <param name="TaskIndex">The index of the chunk's first task.</param>
/// <param name="FirstFrame">The chunk's first frame.</param>
/// <param name="LastFrame">The chunk's last frame.</param>
internal readonly record struct VisionChunkKey(Guid Scene, int TaskIndex, int FirstFrame, int LastFrame)
{
    #region Functions

    /// <summary>The key of a chunk, as <c>Render.FrameBatch.Annotated</c> names it in its result.</summary>
    /// <param name="chunk">The chunk.</param>
    /// <returns>The key; null for a chunk without a task.</returns>
    public static VisionChunkKey? Of(RenderTaskBatchData chunk)
    {
        if (chunk.Tasks.Count == 0)
            return null;

        return new VisionChunkKey(chunk.SceneBlobId, chunk.Tasks[0].TaskIndex, chunk.Tasks.Min(task => task.Frame), chunk.Tasks.Max(task => task.Frame));
    }

    /// <summary>The key a result names.</summary>
    /// <param name="result">The result.</param>
    /// <returns>The key.</returns>
    public static VisionChunkKey Of(RenderAnnotatedBatchData result)
    {
        return new VisionChunkKey(result.SceneBlobId, result.TaskIndex, result.FirstFrame, result.LastFrame);
    }

    #endregion
}
