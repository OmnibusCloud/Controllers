using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Variables;

/// <summary>
/// Variable wrapping the result of one <c>Render.FrameBatch.Annotated</c>: a chunk's two blobs (the PNG
/// archive and the <c>render-annotations/1</c> rows) by id and SHA-256, its label digest, or a node fault.
/// </summary>
[Variable("RenderAnnotatedBatch")]
[MemoryPackable]
public sealed partial class WitVariableRenderAnnotatedBatch : WitVariable<RenderAnnotatedBatchData?>, IWitVariableFactory<WitVariableRenderAnnotatedBatch>
{
    #region Constructors

    /// <summary>Creates the variable under a name, without a value.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    public WitVariableRenderAnnotatedBatch(string name)
        : base(name)
    {
    }

    /// <summary>Creates the variable under a name with a value.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <param name="value">The value.</param>
    [MemoryPackConstructor]
    public WitVariableRenderAnnotatedBatch(string name, RenderAnnotatedBatchData? value)
        : base(name, value)
    {
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type, name and value.</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = 1E-07)
    {
        if (modelBase is not WitVariableRenderAnnotatedBatch variable)
            return false;

        var value = GetValue();
        var otherValue = variable.GetValue();

        return base.Is(modelBase, tolerance)
               && ((value == null && otherValue == null)
                   || (value != null && otherValue != null && value.Is(otherValue, tolerance)));
    }

    /// <summary>Deep copy of the variable.</summary>
    /// <returns>The copy.</returns>
    public override WitVariableRenderAnnotatedBatch Clone()
    {
        return new WitVariableRenderAnnotatedBatch(Name, GetValue()?.Clone());
    }

    #endregion

    #region IWitVariableFactory

    /// <summary>Creates a variable of this type under a name.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <returns>The new variable.</returns>
    public static WitVariableRenderAnnotatedBatch Create(string name)
    {
        return new WitVariableRenderAnnotatedBatch(name);
    }

    #endregion
}
