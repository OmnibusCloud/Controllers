using System.Text.Json;
using OutWit.Controller.AI.Vision.Live.Documents;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// <c>preflight</c>: the template and the manifest uploaded, <c>VisionPreflight</c> run (the template's inventory comes
/// from <c>Render.ValidateBlend</c>, wherever the server places it), and what the controller says printed: whether a run
/// would start, every refusal and warning with its word, the template's objects by pass_index, the drivers that need
/// Python, the options as resolved, the frames, the chunks, the copies and the bound of the images' bytes. What Render
/// says of the template in sentences of its own (<c>IsValid</c>, <c>Issues</c>, <c>Warnings</c>) is in the job's variable
/// <c>inventory</c>, as the preflight has no words for it, and is printed from there: a template that does not render as
/// it is ends <c>VisionDataset</c> as well. With <c>--out</c> the preflight is saved as <c>preflight.json</c>. Exit 1 when
/// a run would not start.
/// </summary>
internal sealed class VisionLivePreflight
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "VisionPreflight";

    private static readonly JsonSerializerOptions JSON = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    #endregion

    #region Fields

    private readonly VisionLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public VisionLivePreflight(VisionLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs the preflight of a kit.
    /// </summary>
    /// <param name="blend">The template (.blend).</param>
    /// <param name="manifest">The manifest.</param>
    /// <param name="options">The run's options as given.</param>
    /// <param name="folder">Where the preflight is saved; null when it is not.</param>
    /// <param name="ct">Stops the tool's part.</param>
    /// <returns>The exit code.</returns>
    public async Task<int> RunAsync(string blend, string manifest, VisionOptionsData options, string? folder, CancellationToken ct)
    {
        Output.WriteLine($"options  : {VisionLiveRunOptions.Describe(options)}");
        var scene = await VisionLiveInput.UploadAsync(m_session, "template", blend, ct);
        var manifestBlob = await VisionLiveInput.UploadAsync(m_session, "manifest", manifest, ct);
        var (job, exit) = await VisionLiveWait.SubmitAsync(m_session, SCRIPT, [new RenderSceneRefData { BlendBlobId = scene }, manifestBlob, options], "where a machine reads the template", ct);
        if (job == null)
            return exit;

        var preflight = await job.ResultAsync<VisionPreflightData>("result", ct);
        if (preflight == null)
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}result   : FAILED: the job's variable result holds no preflight");
            return VisionLiveExitCodes.FAILED;
        }

        var template = Template(await job.ResultAsync<string>("inventory", ct));
        Output.WriteLine($"runnable : {preflight.Runnable && template is not { IsValid: false }}");
        foreach (var refusal in preflight.Refusals)
            Output.WriteLine($"{VisionLiveGuard.LOUD}refused  : {refusal.Code}: {refusal.Detail}");
        foreach (var warning in preflight.Warnings)
            Output.WriteLine($"warning  : {warning.Code}: {warning.Detail}");
        foreach (var issue in template is { IsValid: false } ? template.Issues : [])
            Output.WriteLine($"{VisionLiveGuard.LOUD}render   : {issue}");
        foreach (var warning in template?.Warnings ?? [])
            Output.WriteLine($"render   : warning: {warning}");
        if (template == null)
            Output.WriteLine("render   : the job's variable inventory holds nothing Render.ValidateBlend wrote: whether the template renders as it is was not read");
        Output.WriteLine($"template : engine {preflight.Engine}, view layers {preflight.ViewLayers.Count}, objects by pass_index "
                         + $"[{string.Join(", ", preflight.Inventory.Select(entry => $"{entry.PassIndex}:{entry.Objects}{(entry.Hidden > 0 ? $" ({entry.Hidden} hidden)" : "")}"))}], "
                         + $"scripted drivers {preflight.ScriptedDrivers.Count}");
        Output.WriteLine($"manifest : {preflight.Categories} class(es), {preflight.Instances} instance(s){(preflight.ManifestWord.Length > 0 ? $", refused ({preflight.ManifestWord})" : "")}; "
                         + $"unused [{string.Join(",", preflight.InstancesUnused)}], classes unused [{string.Join(",", preflight.CategoriesUnused)}], unmapped [{string.Join(",", preflight.IndicesUnmapped)}]");
        Output.WriteLine($"resolved : {VisionLiveRunOptions.Describe(preflight.Options)}");
        Output.WriteLine($"plan     : {preflight.Frames} frame(s) in {preflight.Chunks} chunk(s), {preflight.CopiesExpected} copied, images at most {preflight.BytesUpperBound / 1048576.0:F1} MiB");
        if (folder != null)
        {
            File.WriteAllText(Path.Combine(folder, VisionLiveDocuments.PREFLIGHT_FILE), JsonSerializer.Serialize(preflight, JSON));
            Output.WriteLine($"saved    : {Path.Combine(folder, VisionLiveDocuments.PREFLIGHT_FILE)}");
        }

        if (!preflight.Runnable || template is { IsValid: false })
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}result   : FAILED: a run would not start");
            return VisionLiveExitCodes.FAILED;
        }

        Output.WriteLine("result   : OK: a run would start");
        return VisionLiveExitCodes.OK;
    }

    #endregion

    #region Tools

    /// <summary>What <c>Render.ValidateBlend</c> wrote; null when the text is not that.</summary>
    private static RenderValidateBlendData? Template(string? inventory)
    {
        try
        {
            return string.IsNullOrEmpty(inventory) ? null : JsonSerializer.Deserialize<RenderValidateBlendData>(inventory);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
