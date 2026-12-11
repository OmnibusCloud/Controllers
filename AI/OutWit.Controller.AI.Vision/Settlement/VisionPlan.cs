using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The chunks of a run as <c>Render.SplitBatched</c> made them, in frame order: a chunk's place in the plan is
/// its index and its shard's name. A chunk is known by its key (<see cref="VisionChunkKey"/>), which is what a
/// result names and what a chunk of a later round is matched by: the repair and the dispute rounds send chunks
/// of the plan again.
/// </summary>
internal sealed class VisionPlan
{
    #region Fields

    private readonly Dictionary<VisionChunkKey, int> m_indices = new();

    #endregion

    #region Constructors

    /// <summary>Makes the plan of the chunks a run sent first.</summary>
    /// <param name="chunks">Render's chunks, in their order.</param>
    /// <exception cref="InvalidOperationException">A chunk has no task, or two chunks share a key.</exception>
    public VisionPlan(IReadOnlyList<RenderTaskBatchData> chunks)
    {
        Chunks = chunks;
        var frames = new List<IReadOnlyList<int>>(chunks.Count);
        for (var index = 0; index < chunks.Count; index++)
        {
            if (VisionChunkKey.Of(chunks[index]) is not { } key)
                throw new InvalidOperationException($"chunk {index} of the plan has no task");
            if (!m_indices.TryAdd(key, index))
                throw new InvalidOperationException($"chunk {index} of the plan is named as another one is");

            frames.Add([.. chunks[index].Tasks.Select(task => task.Frame).Distinct().Order()]);
        }

        Frames = frames;
    }

    #endregion

    #region Functions

    /// <summary>The index in the plan of a chunk.</summary>
    /// <param name="chunk">The chunk.</param>
    /// <returns>The index; null for a chunk that is not one of the plan's.</returns>
    public int? IndexOf(RenderTaskBatchData chunk)
    {
        return VisionChunkKey.Of(chunk) is { } key && m_indices.TryGetValue(key, out var index) ? index : null;
    }

    /// <summary>The index in the plan of the chunk a result names.</summary>
    /// <param name="result">The result.</param>
    /// <returns>The index; null when it names no chunk of the plan.</returns>
    public int? IndexOf(RenderAnnotatedBatchData result)
    {
        return m_indices.TryGetValue(VisionChunkKey.Of(result), out var index) ? index : null;
    }

    /// <summary>The indices in the plan of the chunks a round sent.</summary>
    /// <param name="issued">The chunks.</param>
    /// <returns>Their indices, in their order.</returns>
    /// <exception cref="InvalidOperationException">A chunk is not one of the plan's.</exception>
    public List<int> IndicesOf(IEnumerable<RenderTaskBatchData> issued)
    {
        var indices = new List<int>();
        foreach (var chunk in issued)
            indices.Add(IndexOf(chunk) ?? throw new InvalidOperationException("a round sent a chunk that is not one of the plan's"));

        return indices;
    }

    #endregion

    #region Properties

    /// <summary>The chunks, in frame order.</summary>
    public IReadOnlyList<RenderTaskBatchData> Chunks { get; }

    /// <summary>The frames of each chunk, ascending, each once: the rows a result of it holds.</summary>
    public IReadOnlyList<IReadOnlyList<int>> Frames { get; }

    #endregion
}
