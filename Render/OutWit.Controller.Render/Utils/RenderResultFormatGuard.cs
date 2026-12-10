using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The host's check that the results of a render are the format the options asked for, where a node
/// could get it wrong without failing. Today that is <see cref="RenderFormat.EXRMultiLayer"/>: a node
/// whose Render controller is older than 1.24.0 does not know the value, falls back to PNG and reports
/// success. The guard reads the first bytes of every result blob (on the host, the server's own copy) and
/// refuses any that is not a multipart OpenEXR, so such a job fails with a message instead of handing
/// PNG files over as EXR. Other formats are not read.
/// </summary>
internal static class RenderResultFormatGuard
{
    #region Functions

    /// <summary>
    /// Throws when a result is not the format <paramref name="options"/> asked for (multilayer EXR only).
    /// </summary>
    /// <param name="blobService">The blob service that holds the results.</param>
    /// <param name="results">The results to check.</param>
    /// <param name="options">The render options of the job.</param>
    /// <param name="activityName">The activity name, for the message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="InvalidOperationException">A result is not a multipart OpenEXR file.</exception>
    public static async Task EnsureAsync(
        IWitBlobService blobService,
        IEnumerable<RenderResultData> results,
        RenderOptionsData? options,
        string activityName,
        CancellationToken cancellationToken = default)
    {
        if (options?.Format != RenderFormat.EXRMultiLayer)
            return;

        foreach (var result in results)
        {
            var path = await blobService.GetLocalPathAsync(result.ImageBlobId);
            var head = await RenderOutputSignature.ReadHeadAsync(path, cancellationToken);
            if (RenderOutputSignature.IsMultipartOpenExr(head))
                continue;

            var kind = RenderOutputSignature.Describe(head);
            var cause = kind == RenderOutputSignature.PNG
                ? "The node that rendered it runs a Render controller older than 1.24.0, which does not know RenderFormat.EXRMultiLayer and writes a PNG instead."
                : "The node's Blender did not write a multipart (multilayer) OpenEXR file.";

            throw new InvalidOperationException(
                $"{activityName}: the result of task {result.Index} is {kind}, not the multilayer OpenEXR RenderOptions.Format asks for. {cause}");
        }
    }

    #endregion
}
