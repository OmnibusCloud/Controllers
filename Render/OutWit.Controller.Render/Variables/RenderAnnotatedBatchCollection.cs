using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Collections;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Collections;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Variables;

/// <summary>
/// Collection of <c>Render.FrameBatch.Annotated</c> results: the output of a <c>Grid.ForEach</c> over the
/// chunks of <c>Render.SplitBatched</c>. It asks Grid which chunk each result was returned for
/// (<see cref="OnGridAnswer"/>) and keeps no type of Grid's: Grid is a host module, and this class is loaded
/// on the nodes too.
/// </summary>
[Variable("RenderAnnotatedBatchCollection")]
[MemoryPackable]
public sealed partial class WitVariableRenderAnnotatedBatchCollection : WitCollection<RenderAnnotatedBatchData?>, IWitVariableFactory<WitVariableRenderAnnotatedBatchCollection>
{
    #region Constructors

    /// <summary>Creates the collection under a name, empty.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    public WitVariableRenderAnnotatedBatchCollection(string name)
        : base(name)
    {
    }

    /// <summary>Creates the collection under a name with its items.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <param name="value">The items.</param>
    [MemoryPackConstructor]
    public WitVariableRenderAnnotatedBatchCollection(string name, IReadOnlyList<RenderAnnotatedBatchData?> value)
        : base(name, value)
    {
    }

    #endregion

    #region Grid

    /// <summary>
    /// What Grid (1.4.0 and later) tells the return collection of a <c>Grid.ForEach</c>, once for every value it
    /// keeps and before the value joins the results: the item of the call's collection the task was made of (a
    /// chunk), and the value the node returned for it, both the very objects. The host remembers which chunk
    /// each result came back for (<see cref="RenderAnnotatedBatchBindings"/>). It never throws and may be called
    /// from several threads.
    /// </summary>
    /// <param name="item">The item the task was made of; null or of another type for a call over something else.</param>
    /// <param name="value">The value the node returned for it.</param>
    public void OnGridAnswer(object? item, object? value)
    {
        RenderAnnotatedBatchBindings.Bind(item, value);
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type, name and items.</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = 1E-07)
    {
        if (modelBase is not WitVariableRenderAnnotatedBatchCollection variable)
            return false;

        return base.Is(modelBase, tolerance)
               && GetValue().Is(variable.GetValue());
    }

    /// <summary>Deep copy of the collection, as a list.</summary>
    /// <returns>The copy.</returns>
    public override WitVariableRenderAnnotatedBatchCollection Clone()
    {
        var items = new List<RenderAnnotatedBatchData?>();
        foreach (var item in GetValue() ?? [])
            items.Add(item?.Clone());

        return new WitVariableRenderAnnotatedBatchCollection(Name, items);
    }

    #endregion

    #region IWitVariableFactory

    /// <summary>Creates a collection of this type under a name.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <returns>The new collection.</returns>
    public static WitVariableRenderAnnotatedBatchCollection Create(string name)
    {
        return new WitVariableRenderAnnotatedBatchCollection(name);
    }

    #endregion
}
