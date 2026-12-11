using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Collections;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Collections;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Variables;

/// <summary>
/// What the nodes returned for the chunks of a fan-out of <c>Render.FrameBatch.Annotated</c>: the return
/// collection Vision's scripts name for every <c>Grid.ForEach</c>. Its items are Render's results
/// (<see cref="RenderAnnotatedBatchData"/>); the collection is Vision's own, so that Grid tells Vision which
/// chunk each answer was returned for (<see cref="OnGridAnswer"/>).
/// <para>
/// A result names its chunk by its scene, its first task's index and its frames, and that is the node's word.
/// Grid (1.4.0 and later) knows which task, and so which chunk, a value came back for. The host remembers the
/// pair for the result object (<see cref="VisionAnswerBindings"/>), never in the collection's items: nothing
/// of it is copied by <see cref="Clone"/> or travels with the collection.
/// </para>
/// </summary>
[Variable("VisionAnswerCollection")]
[MemoryPackable]
public sealed partial class WitVariableVisionAnswerCollection : WitCollection<RenderAnnotatedBatchData?>, IWitVariableFactory<WitVariableVisionAnswerCollection>
{
    #region Constructors

    /// <summary>Creates the collection under a name, empty.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    public WitVariableVisionAnswerCollection(string name)
        : base(name)
    {
    }

    /// <summary>Creates the collection under a name with its items.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <param name="value">The items.</param>
    [MemoryPackConstructor]
    public WitVariableVisionAnswerCollection(string name, IReadOnlyList<RenderAnnotatedBatchData?> value)
        : base(name, value)
    {
    }

    #endregion

    #region Grid

    /// <summary>
    /// What Grid (1.4.0 and later) tells the return collection of a <c>Grid.ForEach</c>, once for every value it
    /// keeps and before the value joins the results: the item of the call's collection the task was made of (a
    /// chunk of <c>Render.SplitBatched</c>), and the value the node returned for it, both the very objects. The
    /// host remembers which chunk each result came back for (<see cref="VisionAnswerBindings"/>). It never
    /// throws and may be called from several threads.
    /// </summary>
    /// <param name="item">The item the task was made of; null or of another type for a call over something else.</param>
    /// <param name="value">The value the node returned for the task.</param>
    public void OnGridAnswer(object? item, object? value)
    {
        VisionAnswerBindings.Bind(item, value);
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitVariableVisionAnswerCollection variable)
            return false;

        return base.Is(modelBase, tolerance)
               && GetValue().Is(variable.GetValue());
    }

    /// <summary>Deep copy of the collection.</summary>
    /// <returns>The copy.</returns>
    public override WitVariableVisionAnswerCollection Clone()
    {
        var items = new List<RenderAnnotatedBatchData?>();
        foreach (var item in GetValue() ?? [])
            items.Add(item?.Clone());

        return new WitVariableVisionAnswerCollection(Name, items);
    }

    #endregion

    #region IWitVariableFactory

    /// <summary>Creates a collection of this type under a name.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <returns>The new collection.</returns>
    public static WitVariableVisionAnswerCollection Create(string name)
    {
        return new WitVariableVisionAnswerCollection(name);
    }

    #endregion
}
