using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The options a run goes by, held and resolved once for every activity of a script. A preview is told by its
/// options' flag (<see cref="VisionOptionsData.Preview"/>), which only <c>Vision.Preview</c> sets, never by their
/// shape: a preview's options are held to the preview's shape, and a dataset's never take the preview's chunks of 8.
/// Everything else that reaches Render is pinned here, not offered: Cycles, a multilayer EXR of half floats, the
/// object index pass.
/// </summary>
internal static class VisionRunOptions
{
    #region Functions

    /// <summary>The options a run goes by: held to their rules (a preview's to a preview's), then resolved.</summary>
    /// <param name="options">The options the script was given.</param>
    /// <returns>The options as the run uses them.</returns>
    /// <exception cref="InvalidOperationException">An option is out of range: the message names every one by its word.</exception>
    public static VisionOptionsData Runnable(VisionOptionsData options)
    {
        Refuse(VisionOptionsRules.Check(options));
        return VisionOptionsRules.Resolve(options);
    }

    /// <summary>The options of a preview of a run: its first 32 frames in chunks of 8, without copies, flagged as a preview's.</summary>
    /// <param name="options">The run's options.</param>
    /// <returns>The preview's options.</returns>
    /// <exception cref="InvalidOperationException">An option a preview keeps is out of range.</exception>
    public static VisionOptionsData Preview(VisionOptionsData options)
    {
        var preview = VisionOptionsRules.Preview(options);
        Refuse(VisionOptionsRules.Check(preview));
        return preview;
    }

    /// <summary>The Render options a run sends with every chunk.</summary>
    /// <param name="resolved">The options as the run uses them.</param>
    /// <returns>Cycles, a multilayer EXR of half floats with the object index pass, and the run's resolution, samples, denoiser and chunk size (0 for the scene's own).</returns>
    public static RenderOptionsData RenderOptionsOf(VisionOptionsData resolved)
    {
        return new RenderOptionsData
        {
            Engine = RenderEngine.Cycles,
            Format = RenderFormat.EXRMultiLayer,
            ColorDepth = RenderColorDepth.Sixteen,
            ResolutionX = resolved.ResolutionX,
            ResolutionY = resolved.ResolutionY,
            Samples = resolved.Samples,
            Denoise = resolved.Denoise,
            BatchSize = resolved.BatchSize,
            PassObjectIndex = true
        };
    }

    #endregion

    #region Tools

    private static void Refuse(IReadOnlyList<VisionRefusalData> refusals)
    {
        if (refusals.Count > 0)
            throw new InvalidOperationException($"The run's options are refused: {string.Join("; ", refusals.Select(refusal => $"{refusal.Code}: {refusal.Detail}"))}.");
    }

    #endregion
}
