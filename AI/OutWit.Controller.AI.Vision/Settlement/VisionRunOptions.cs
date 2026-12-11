using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The options a run goes by, held and resolved once for every activity of a script. A preview's options are the
/// ones <c>Vision.Preview</c> makes: a sampling rate of 0 and chunks of 8 frames over at most 32 frames, which no
/// dataset run may have, so options of that shape are a preview's. Everything else that reaches Render is pinned
/// here, not offered: Cycles, a multilayer EXR of half floats, the object index pass.
/// </summary>
internal static class VisionRunOptions
{
    #region Functions

    /// <summary>Whether options are a preview's, as <c>Vision.Preview</c> makes them.</summary>
    /// <param name="options">The options.</param>
    /// <returns>True for a preview's.</returns>
    public static bool IsPreview(VisionOptionsData options)
    {
        return options.SamplingRate == 0 && options.BatchSize == VisionOptionsRules.PREVIEW_BATCH_SIZE
                                         && VisionOptionsRules.Frames(options) is > 0 and <= VisionOptionsRules.PREVIEW_FRAMES;
    }

    /// <summary>The options a run goes by: held to their rules, then resolved (a preview's as a preview).</summary>
    /// <param name="options">The options the script was given.</param>
    /// <returns>The options as the run uses them.</returns>
    /// <exception cref="InvalidOperationException">An option is out of range: the message names every one by its word.</exception>
    public static VisionOptionsData Runnable(VisionOptionsData options)
    {
        var preview = IsPreview(options);
        var refusals = VisionOptionsRules.Check(options, preview);
        if (refusals.Count > 0)
            throw new InvalidOperationException($"The run's options are refused: {string.Join("; ", refusals.Select(refusal => $"{refusal.Code}: {refusal.Detail}"))}.");

        return VisionOptionsRules.Resolve(options, preview);
    }

    /// <summary>The options of a preview of a run: its first 32 frames in chunks of 8, without copies.</summary>
    /// <param name="options">The run's options.</param>
    /// <returns>The preview's options.</returns>
    /// <exception cref="InvalidOperationException">An option a preview keeps is out of range.</exception>
    public static VisionOptionsData Preview(VisionOptionsData options)
    {
        var refusals = VisionOptionsRules.Check(options, preview: true);
        if (refusals.Count > 0)
            throw new InvalidOperationException($"The run's options are refused: {string.Join("; ", refusals.Select(refusal => $"{refusal.Code}: {refusal.Detail}"))}.");

        return VisionOptionsRules.Resolve(options, preview: true);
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
}
