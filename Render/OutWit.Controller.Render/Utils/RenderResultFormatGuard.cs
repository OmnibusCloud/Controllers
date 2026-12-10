using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The host's check that a render's results are the format the options asked for, where a node could get
/// it wrong without failing. Today that is <see cref="RenderFormat.EXRMultiLayer"/>: a node whose Render
/// controller is older than 1.24.0 does not know the value, falls back to PNG and reports success.
///
/// The guard reads the first bytes of the FIRST result only (the lowest task index) and refuses it when it
/// is not a multipart OpenEXR, so such a job fails with a message instead of handing PNG files over as EXR.
/// One result is enough to tell whether the job's nodes know the format, since an old node writes PNG for
/// every frame it renders; reading every result would cost a server-side copy of every frame (the host's
/// blob service materialises a blob to read it), for a check whose real protection is the controller
/// fence, which keeps a job on nodes that run the server's Render version. Other formats are not read.
/// </summary>
internal static class RenderResultFormatGuard
{
    #region Functions

    /// <summary>
    /// Throws when the first result (by task index) is not the format <paramref name="options"/> asked for
    /// (multilayer EXR only).
    /// </summary>
    /// <param name="blobService">The blob service that holds the results.</param>
    /// <param name="results">The results of the job.</param>
    /// <param name="options">The render options of the job.</param>
    /// <param name="activityName">The activity name, for the message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="InvalidOperationException">The first result is not a multipart OpenEXR file.</exception>
    public static async Task EnsureAsync(
        IWitBlobService blobService,
        IEnumerable<RenderResultData> results,
        RenderOptionsData? options,
        string activityName,
        CancellationToken cancellationToken = default)
    {
        if (options?.Format != RenderFormat.EXRMultiLayer)
            return;

        var first = results.OrderBy(result => result.Index).FirstOrDefault();
        if (first == null)
            return;

        var path = await blobService.GetLocalPathAsync(first.ImageBlobId);
        var head = await RenderOutputSignature.ReadHeadAsync(path, cancellationToken);
        if (RenderOutputSignature.IsMultipartOpenExr(head))
            return;

        var kind = RenderOutputSignature.Describe(head);
        var cause = kind == RenderOutputSignature.PNG
            ? "The node that rendered it runs a Render controller older than 1.24.0, which does not know RenderFormat.EXRMultiLayer and writes a PNG instead."
            : "The node's Blender did not write a multipart (multilayer) OpenEXR file.";

        throw new InvalidOperationException(
            $"{activityName}: the result of task {first.Index} is {kind}, not the multilayer OpenEXR RenderOptions.Format asks for. {cause}");
    }

    #endregion
}
