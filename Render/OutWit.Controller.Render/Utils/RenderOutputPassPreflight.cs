using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The preflight rules of the multilayer EXR and the object index pass, shared by every preflight
/// (still, frames, tiled still, video). Each refusal starts with its word, a stable identifier a host
/// can match, followed by a colon and the sentence for a person: <c>object_index_needs_cycles: ...</c>.
/// </summary>
internal static class RenderOutputPassPreflight
{
    #region Constants

    /// <summary><see cref="RenderOptionsData.PassObjectIndex"/> without <see cref="RenderFormat.EXRMultiLayer"/>.</summary>
    public const string OBJECT_INDEX_NEEDS_MULTILAYER = "object_index_needs_multilayer";

    /// <summary><see cref="RenderOptionsData.PassObjectIndex"/> with an engine other than Cycles.</summary>
    public const string OBJECT_INDEX_NEEDS_CYCLES = "object_index_needs_cycles";

    /// <summary><see cref="RenderFormat.EXRMultiLayer"/> with <see cref="RenderColorDepth.Eight"/>.</summary>
    public const string MULTILAYER_DEPTH_EIGHT = "multilayer_depth_eight";

    #endregion

    #region Functions

    /// <summary>
    /// The refusals the options earn, each <c>word: sentence</c>; empty when none.
    /// </summary>
    /// <param name="options">The render options of the request.</param>
    /// <returns>The refusals, in a fixed order.</returns>
    public static IReadOnlyList<string> Evaluate(RenderOptionsData options)
    {
        var issues = new List<string>();

        if (options.PassObjectIndex && options.Format != RenderFormat.EXRMultiLayer)
            issues.Add($"{OBJECT_INDEX_NEEDS_MULTILAYER}: RenderOptions.PassObjectIndex writes the object index pass into a multilayer OpenEXR; set Format to EXRMultiLayer (it is {options.Format}).");

        if (options.PassObjectIndex && options.Engine != RenderEngine.Cycles)
            issues.Add($"{OBJECT_INDEX_NEEDS_CYCLES}: RenderOptions.PassObjectIndex needs Cycles; {options.Engine} writes no object index pass.");

        if (options.Format == RenderFormat.EXRMultiLayer && options.ColorDepth == RenderColorDepth.Eight)
            issues.Add($"{MULTILAYER_DEPTH_EIGHT}: a multilayer OpenEXR has no 8-bit depth; leave ColorDepth at Default or Sixteen (half float) or set ThirtyTwo.");

        return issues;
    }

    #endregion
}
