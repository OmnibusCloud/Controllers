using System.Runtime.CompilerServices;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// Which chunk every <c>Render.FrameBatch.Annotated</c> result was returned for, as the platform told the
/// host. A result names its frames, and that is the node's word: a node given two chunks may answer both
/// with the result of one. Grid (1.4.0 and later) knows which item each task was made of and tells the return
/// collection of a <c>Grid.ForEach</c> of every value it keeps
/// (<c>OnGridAnswer</c> of <see cref="Variables.WitVariableRenderAnnotatedBatchCollection"/>); the collection
/// hands the pair on to this table, and a host that compares copies (Vision) looks each result up here.
/// An older Grid tells nothing, and every result is then unbound.
/// <para>
/// What is remembered hangs on the result object, by its identity, and does not keep it alive. No member of a
/// type that travels carries it, so a node cannot say it of itself. A copy of a result (a clone, a result read
/// back from bytes) is another object and is not bound. A result told for two chunks is bound to neither: it
/// answers at most one, and nobody can say which. Grid may call from several threads; nothing here throws for
/// what it is given, since an exception would only leave the result unbound.
/// </para>
/// </summary>
public static class RenderAnnotatedBatchBindings
{
    #region Constants

    private static readonly ConditionalWeakTable<RenderAnnotatedBatchData, StrongBox<RenderTaskBatchData?>> BINDINGS = new();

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

        var binding = new StrongBox<RenderTaskBatchData?>(chunk);
        if (BINDINGS.TryAdd(result, binding))
            return;

        // Told before: for the same chunk it changes nothing; for another one the result is bound to neither.
        if (!BINDINGS.TryGetValue(result, out var known) || !ReferenceEquals(known.Value, chunk))
            BINDINGS.AddOrUpdate(result, new StrongBox<RenderTaskBatchData?>(null));
    }

    /// <summary>
    /// The chunk a result was returned for, as the platform told it.
    /// </summary>
    /// <param name="result">The result, the object the collection holds.</param>
    /// <returns>The chunk, the very item of the call's collection; null for a result nothing was told of, or one told for two chunks.</returns>
    public static RenderTaskBatchData? ChunkOf(RenderAnnotatedBatchData result)
    {
        return BINDINGS.TryGetValue(result, out var binding) ? binding.Value : null;
    }

    /// <summary>
    /// Whether the platform told anything of a result: a result told for two chunks is told, and bound to none.
    /// </summary>
    /// <param name="result">The result, the object the collection holds.</param>
    /// <returns>True when Grid told the collection of it.</returns>
    public static bool IsTold(RenderAnnotatedBatchData result)
    {
        return BINDINGS.TryGetValue(result, out _);
    }

    #endregion
}
