using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The template of a run, held before anything is sent: a dataset whose template cannot give what its documents say
/// would look right and be wrong. What the preflight refuses ends the run with the preflight's words; what
/// <c>Render.ValidateBlend</c> says keeps the scene from rendering as it is (a missing texture or library, a simulation
/// that is not baked) ends it with Render's sentences; and a template that is not packed ends it as well.
/// </summary>
internal static class VisionRunTemplate
{
    #region Functions

    /// <summary>Holds a template to the rules of a run.</summary>
    /// <param name="inventory">The template's inventory, as <c>Render.ValidateBlend</c> reports it.</param>
    /// <param name="manifest">The run's manifest.</param>
    /// <param name="options">The run's options as given.</param>
    /// <param name="storageRoom">The bytes one job may store on the server; 0 when the server does not say.</param>
    /// <returns>What the author should know and no document says: the preflight's warnings and Render's.</returns>
    /// <exception cref="InvalidOperationException">The run is refused: the message says why.</exception>
    public static IReadOnlyList<string> Hold(RenderValidateBlendData inventory, VisionManifestData manifest, VisionOptionsData options, long storageRoom)
    {
        if (!inventory.IsValid)
            throw new InvalidOperationException($"The template does not render as it is: {string.Join(" ", inventory.Issues)}");

        var preflight = VisionPreflightRules.Evaluate(inventory, new VisionManifestReading(manifest, null), options, storageRoom);
        if (!preflight.Runnable)
            throw new InvalidOperationException($"The run is refused: {string.Join("; ", preflight.Refusals.Select(Text))}.");

        return [.. preflight.Warnings.Select(Text), .. inventory.Warnings];
    }

    /// <summary>
    /// Holds a template to being one packed <c>.blend</c>. Files beside it would travel inside every chunk, where a
    /// machine's share has room for few of them, the validation would not see them, and the provenance would name a
    /// template without them.
    /// </summary>
    /// <param name="scene">The scene the run was given.</param>
    /// <exception cref="InvalidOperationException">The scene has files beside it.</exception>
    public static void HoldPacked(RenderSceneRefData scene)
    {
        if (scene.AttachedFiles.Count > 0)
            throw new InvalidOperationException(
                $"The template is not packed: {scene.AttachedFiles.Count} file(s) lie beside its .blend. Pack them into it (File > External Data > Pack Resources) and send the .blend alone.");
    }

    #endregion

    #region Tools

    private static string Text(VisionRefusalData refusal)
    {
        return $"{refusal.Code}: {refusal.Detail}";
    }

    #endregion
}
