using System.Runtime.CompilerServices;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// Which chunk every result was returned for, as the platform told the host. A result names its chunk (its
/// scene, its first task's index, its frames), and that is the node's word: a node that was given two chunks
/// may answer both with the result of one. Grid (1.4.0 and later) knows which item each task was made of and
/// tells the return collection of a <c>Grid.ForEach</c> of every value it keeps
/// (<c>OnGridAnswer</c> of <see cref="Variables.WitVariableVisionAnswerCollection"/>); the collection hands the
/// pair on to this table, and the intake (<see cref="VisionIntake"/>) looks each result up when it reads its
/// fan-out.
/// <para>
/// What is remembered hangs on the result object, by its identity, and does not keep it alive. No member of a
/// type that travels carries it, so a node cannot say it of itself. A copy of a result is another object and is
/// not bound. A result told for two chunks is bound to neither: it answers at most one, and nobody can say
/// which. Grid may call from several threads; nothing here throws for what it is given, since an exception
/// would only leave the result unbound.
/// </para>
/// </summary>
internal static class VisionAnswerBindings
{
    #region Constants

    private static readonly ConditionalWeakTable<RenderAnnotatedBatchData, StrongBox<RenderTaskBatchData?>> CHUNKS = new();

    #endregion

    #region Functions

    /// <summary>
    /// Remembers that a result was returned for a task of a chunk. Anything else (no item, no value, an item
    /// that is no chunk, a value that is no result) is not remembered.
    /// </summary>
    /// <param name="item">The item of the call's collection the task was made of.</param>
    /// <param name="value">The value the node returned for it, as it joins the results.</param>
    public static void Bind(object? item, object? value)
    {
        if (item is not RenderTaskBatchData chunk || value is not RenderAnnotatedBatchData result)
            return;

        if (CHUNKS.TryAdd(result, new StrongBox<RenderTaskBatchData?>(chunk)))
            return;

        // Told before: for the same chunk it changes nothing; for another one the result is bound to neither.
        if (!CHUNKS.TryGetValue(result, out var known) || !ReferenceEquals(known.Value, chunk))
            CHUNKS.AddOrUpdate(result, new StrongBox<RenderTaskBatchData?>(null));
    }

    /// <summary>Whether the platform told the host anything of a result.</summary>
    /// <param name="result">The result, the object the collection holds.</param>
    /// <returns>True when it was told, for one chunk or for two.</returns>
    public static bool IsTold(RenderAnnotatedBatchData result)
    {
        return CHUNKS.TryGetValue(result, out _);
    }

    /// <summary>The chunk a result was returned for, as the platform told it.</summary>
    /// <param name="result">The result, the object the collection holds.</param>
    /// <returns>The chunk; null for a result told for two chunks, and for one nothing was told of.</returns>
    public static RenderTaskBatchData? ChunkOf(RenderAnnotatedBatchData result)
    {
        return CHUNKS.TryGetValue(result, out var chunk) ? chunk.Value : null;
    }

    #endregion
}
