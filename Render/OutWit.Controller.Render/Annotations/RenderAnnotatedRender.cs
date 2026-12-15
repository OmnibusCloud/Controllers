using System.Globalization;
using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The render of one annotated chunk, with the device ladder of every Cycles batch
/// (<see cref="BlenderDeviceLadder"/>): the node's known-good GPU backend or the probe first, the next
/// available backend when one fails, the CPU when the GPU runs out of memory or no backend is left. So a GPU
/// that fails ends in a CPU render of the chunk, not in a chunk without an answer. An attempt on a GPU also
/// counts as failed when Blender exits with 0 and a frame's EXR or PNG is missing or empty.
///
/// Every attempt renders into a folder of its own: no file of a failed attempt can become a row. A scene the
/// configuration refuses (<see cref="RenderAnnotatedCommandLine.REFUSED_MARKER"/>) is not tried again: no device
/// changes it.
/// </summary>
internal static class RenderAnnotatedRender
{
    #region Constants

    /// <summary>
    /// The exit code an attempt is given when Blender exited with 0 on a GPU and left a frame without its files.
    /// </summary>
    public const int FILES_MISSING_EXIT_CODE = -1;

    private const string EXR_FOLDER = "exr";

    #endregion

    #region Functions

    /// <summary>
    /// Renders a chunk.
    /// </summary>
    /// <param name="blender">Runs Blender.</param>
    /// <param name="blendPath">The scene.</param>
    /// <param name="options">The task's options.</param>
    /// <param name="frames">The chunk's frames, ascending.</param>
    /// <param name="workDir">The chunk's work folder; each attempt gets a folder in it.</param>
    /// <param name="logger">The activity's logger.</param>
    /// <param name="cancellationToken">Cancels the render.</param>
    /// <returns>The frames of the attempt that rendered them.</returns>
    /// <exception cref="RenderAnnotatedFaultException">The scene was refused, or the last attempt failed.</exception>
    public static async Task<RenderAnnotatedFrames> RenderAsync(
        BlenderCall blender,
        string blendPath, RenderOptionsData options, IReadOnlyList<int> frames, string workDir, ILogger logger,
        CancellationToken cancellationToken)
    {
        var attempt = 0;
        var exrDir = string.Empty;

        var result = await BlenderDeviceLadder.RenderAsync(
            RenderEngine.Cycles,
            async device =>
            {
                exrDir = Path.Combine(workDir, $"{EXR_FOLDER}-{++attempt}");
                Directory.CreateDirectory(Path.Combine(exrDir, RenderAnnotatedCommandLine.PNG_FOLDER));
                return await RunAttemptAsync(blender, blendPath, options, frames, exrDir, device, cancellationToken);
            },
            () => TryDelete(exrDir),
            $"{RenderAnnotator.LOG_PREFIX} frames {frames[0]}..{frames[^1]}",
            logger);

        ThrowIfFailed(result, logger);

        var rendered = Read(result, exrDir);
        logger.LogInformation("{Prefix}: frames {First}..{Last} rendered on {Backend}",
            RenderAnnotator.LOG_PREFIX, frames[0], frames[^1], rendered.Backend?.ToString() ?? "an unnamed backend");
        return rendered;
    }

    #endregion

    #region Tools

    private static async Task<RenderBlenderInvocationResult> RunAttemptAsync(
        BlenderCall blender,
        string blendPath, RenderOptionsData options, IReadOnlyList<int> frames, string exrDir, RenderDevice? device,
        CancellationToken cancellationToken)
    {
        var exrBase = BlenderFrameCommandLine.ChunkOutputBase(exrDir);
        var args = RenderAnnotatedCommandLine.Build(blendPath, frames[0], frames[^1], exrBase, options, device);
        var (exitCode, stdout, stderr) = await blender(args, cancellationToken);
        var result = BlenderInvocationParser.Parse(exitCode, stdout, stderr);

        // A device that did not hold is the device's failure: the ladder goes on. Anything else is the scene's.
        var refused = BlenderInvocationParser.ParseMarker(stdout, RenderAnnotatedCommandLine.REFUSED_MARKER);
        if (refused != null && refused != RenderAnnotatedCommandLine.REFUSED_DEVICE)
            result.ConfigurationRefused = refused;

        if (result.ExitCode == 0 && BlenderInvocationParser.IsGpuBackend(result.SelectedRenderBackend) && !HasEveryFile(exrBase, frames))
            result.ExitCode = FILES_MISSING_EXIT_CODE;

        return result;
    }

    private static bool HasEveryFile(string exrBase, IReadOnlyList<int> frames)
    {
        var pngDir = PngDir(exrBase);
        return frames.All(frame =>
            HasContent(BlenderRenderedFiles.Find(exrBase, frame, RenderFormat.EXRMultiLayer))
            && HasContent(RenderAnnotator.FindPng(pngDir, frame)));
    }

    private static bool HasContent(string? path)
    {
        return path != null && new FileInfo(path).Length > 0;
    }

    private static void ThrowIfFailed(RenderBlenderInvocationResult result, ILogger logger)
    {
        var refused = BlenderInvocationParser.ParseMarker(result.Stdout, RenderAnnotatedCommandLine.REFUSED_MARKER);
        if (refused != null)
        {
            logger.LogWarning("{Prefix}: the configuration did not hold ({Refused})", RenderAnnotator.LOG_PREFIX, refused);
            throw new RenderAnnotatedFaultException(refused.Split(',').Contains(RenderAnnotatedCommandLine.REFUSED_LAYERS)
                ? RenderAnnotatedFault.INDEX_MISSING
                : RenderAnnotatedFault.BLENDER_FAILED);
        }

        if (result.ExitCode == 0)
            return;

        logger.LogWarning("{Prefix}: Blender exited with {ExitCode}{Stamps}", RenderAnnotator.LOG_PREFIX, result.ExitCode,
            result.StampsRefused != null ? ", a stamp could not be switched off" : string.Empty);
        throw new RenderAnnotatedFaultException(RenderAnnotatedFault.BLENDER_FAILED);
    }

    private static RenderAnnotatedFrames Read(RenderBlenderInvocationResult result, string exrDir)
    {
        var size = BlenderInvocationParser.ParseMarker(result.Stdout, RenderAnnotatedCommandLine.SIZE_MARKER)?.Split('x');
        if (size is not { Length: 2 }
            || !int.TryParse(size[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
            || !int.TryParse(size[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height)
            || width <= 0 || height <= 0)
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.BLENDER_FAILED);

        var version = BlenderInvocationParser.ParseMarker(result.Stdout, RenderAnnotatedCommandLine.BLENDER_MARKER);
        var exrBase = BlenderFrameCommandLine.ChunkOutputBase(exrDir);
        return new RenderAnnotatedFrames(
            width, height, string.IsNullOrWhiteSpace(version) ? string.Empty : $"Blender {version}",
            result.SelectedRenderBackend, exrBase, PngDir(exrBase));
    }

    private static string PngDir(string exrBase)
    {
        return Path.Combine(Path.GetDirectoryName(exrBase) ?? string.Empty, RenderAnnotatedCommandLine.PNG_FOLDER);
    }

    private static void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // Best effort: the next attempt has a folder of its own, and the chunk's folder goes at the end.
        }
    }

    #endregion
}
