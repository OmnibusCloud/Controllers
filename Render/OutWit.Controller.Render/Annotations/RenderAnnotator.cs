using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// <c>Render.FrameBatch.Annotated</c> on a node, one chunk:
/// <list type="number">
/// <item>the scene and its attachments are downloaded, as <c>Render.FrameBatch</c> downloads them;</item>
/// <item>the chunk renders in one Blender process (<see cref="RenderAnnotatedCommandLine"/>), on the node's GPU
/// when it has one and on the CPU when it has none or the GPU fails (<see cref="RenderAnnotatedRender"/>): a
/// multilayer EXR and a PNG a frame;</item>
/// <item>each frame, in frame order, gets its row (<see cref="RenderFrameAnnotator"/>), written to the
/// annotations blob (<see cref="RenderAnnotationsWriter"/>), and its filtered PNG goes into the archive
/// (<see cref="RenderImageArchive"/>); then its EXR is deleted;</item>
/// <item>both blobs are uploaded and named in the result by id and SHA-256, with the package's label digest.</item>
/// </list>
/// A node fault ends the chunk with its word and no blobs. So does every other failure of the chunk (a full disk, a
/// file another process holds, memory): it is <see cref="RenderAnnotatedFault.BLENDER_FAILED"/>, its type in the
/// node's log. A node returns its whole share at once, and one chunk that ended in an exception would cost every
/// chunk it had finished. Two things still end in an exception: a cancel, and a node without Blender, which renders
/// none of its share and should give all of it back. What is checked, and what is written, is the same
/// whatever rendered the frames: nothing of the device is in a row, an archive or the result. Nothing the chunk
/// logs on the node carries a path, a message of Blender or of an exception, or a time: the chunk's frames,
/// counts, words (the render backend's among them) and exit codes only.
/// </summary>
internal sealed class RenderAnnotator
{
    #region Constants

    /// <summary>
    /// What every line this class logs starts with.
    /// </summary>
    public const string LOG_PREFIX = "Render.FrameBatch.Annotated";

    /// <summary>
    /// The file name of the archive blob.
    /// </summary>
    public const string ARCHIVE_FILE = "images.zip";

    /// <summary>
    /// The file name of the annotations blob.
    /// </summary>
    public const string ANNOTATIONS_FILE = "annotations.jsonl";

    #endregion

    #region Fields

    private readonly IWitBlobService m_blobService;

    private readonly IWitTempStorage m_tempStorage;

    private readonly ILogger m_logger;

    private readonly Func<BlenderCall> m_blender;

    #endregion

    #region Constructors

    /// <summary>
    /// The annotator of a node.
    /// </summary>
    /// <param name="blobService">The node's blob service.</param>
    /// <param name="tempStorage">Where the chunk's files are written and deleted.</param>
    /// <param name="logger">The activity's logger.</param>
    /// <param name="blender">Gives the node's Blender; called once the scene is downloaded.</param>
    public RenderAnnotator(IWitBlobService blobService, IWitTempStorage tempStorage, ILogger logger, Func<BlenderCall> blender)
    {
        m_blobService = blobService;
        m_tempStorage = tempStorage;
        m_logger = logger;
        m_blender = blender;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Renders and labels a chunk.
    /// </summary>
    /// <param name="batch">The chunk: full frames of one scene.</param>
    /// <param name="jobId">The job, for the work folders.</param>
    /// <param name="cancellationToken">Cancels the chunk.</param>
    /// <returns>The result: two blobs and the label digest, or a fault.</returns>
    /// <exception cref="InvalidOperationException">The chunk is empty or holds a tile, or the node has no Blender.</exception>
    /// <exception cref="OperationCanceledException">The chunk was cancelled.</exception>
    public async Task<RenderAnnotatedBatchData> AnnotateAsync(RenderTaskBatchData batch, Guid jobId, CancellationToken cancellationToken)
    {
        if (batch.Tasks.Count == 0)
            throw new InvalidOperationException($"{LOG_PREFIX} received an empty batch.");
        if (batch.Tasks.Any(task => !task.IsFullFrame))
            throw new InvalidOperationException($"{LOG_PREFIX} renders full frames only; tiled tasks must use Render.Frame.");

        var frames = batch.Tasks.Select(task => task.Frame).Distinct().Order().ToList();
        var result = new RenderAnnotatedBatchData
        {
            SceneBlobId = batch.SceneBlobId,
            FirstFrame = frames[0],
            LastFrame = frames[^1],
            TaskIndex = batch.Tasks[0].TaskIndex,
            ReaderVersion = RenderExrIndexReader.ReaderVersion
        };

        var workDir = Path.Combine(m_tempStorage.RootPath, "witcloud_render", jobId.ToString("N"), $"annotated_{Guid.NewGuid():N}");
        string? sceneWorkingDir = null;
        var hasBlender = true;
        try
        {
            Directory.CreateDirectory(workDir);

            string blendPath;
            try
            {
                blendPath = await m_blobService.GetLocalPathAsync(batch.SceneBlobId);
                if (batch.Attachments.Count > 0)
                {
                    (blendPath, sceneWorkingDir) = await RenderSceneAttachmentTransfer.PrepareWorkingSceneAsync(
                        m_blobService, m_tempStorage.RootPath, blendPath, batch.Attachments, jobId, batch.Tasks[0].TaskIndex, cancellationToken);
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                return Faulted(result, RenderAnnotatedFault.DOWNLOAD_FAILED, exception);
            }

            hasBlender = false;
            var blender = m_blender();
            hasBlender = true;

            var rendered = await RenderAnnotatedRender.RenderAsync(blender, blendPath, batch.Options, frames, workDir, m_logger, cancellationToken);
            result.BlenderVersion = rendered.BlenderVersion;

            var archivePath = Path.Combine(workDir, ARCHIVE_FILE);
            var annotationsPath = Path.Combine(workDir, ANNOTATIONS_FILE);
            var (rows, labelDigest) = Collect(frames, rendered, archivePath, annotationsPath, cancellationToken);

            try
            {
                result.ImagesSha256 = await Sha256Async(archivePath, cancellationToken);
                result.AnnotationsSha256 = await Sha256Async(annotationsPath, cancellationToken);
                result.ImagesBlobId = await m_blobService.UploadFileAsync(archivePath);
                result.AnnotationsBlobId = await m_blobService.UploadFileAsync(annotationsPath);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                return Faulted(result, RenderAnnotatedFault.UPLOAD_FAILED, exception);
            }

            result.LabelDigest = labelDigest;
            result.Frames = rows;
            m_logger.LogInformation("{Prefix}: frames {First}..{Last}, {Rows} rows", LOG_PREFIX, result.FirstFrame, result.LastFrame, rows);
            return result;
        }
        catch (RenderAnnotatedFaultException fault)
        {
            return Faulted(result, fault.Fault, null);
        }
        catch (Exception exception) when (hasBlender && !cancellationToken.IsCancellationRequested)
        {
            return Faulted(result, RenderAnnotatedFault.BLENDER_FAILED, exception);
        }
        finally
        {
            TryDelete(workDir);
            RenderSceneAttachmentTransfer.TryDeleteWorkingScene(sceneWorkingDir);
        }
    }

    /// <summary>
    /// Writes the two blobs of a chunk <see cref="RenderAnnotatedRender"/> rendered.
    /// </summary>
    /// <param name="frames">The chunk's frames, ascending.</param>
    /// <param name="rendered">The rendered frames.</param>
    /// <param name="archivePath">Where the archive is written.</param>
    /// <param name="annotationsPath">Where the annotations blob is written.</param>
    /// <param name="cancellationToken">Cancels the writing.</param>
    /// <returns>The rows written and the package's label digest.</returns>
    /// <exception cref="RenderAnnotatedFaultException">A node fault.</exception>
    public static (int Rows, string LabelDigest) Collect(
        IReadOnlyList<int> frames, RenderAnnotatedFrames rendered, string archivePath, string annotationsPath, CancellationToken cancellationToken)
    {
        return Collect(frames, rendered.Width, rendered.Height, rendered.FindExr, rendered.FindPng, archivePath, annotationsPath, cancellationToken);
    }

    /// <summary>
    /// Writes a rendered chunk's two blobs: a row a frame, in frame order, into the annotations blob, and
    /// the filtered PNG of every ok frame into the archive. Each frame's EXR is deleted once its row is
    /// written.
    /// </summary>
    /// <param name="frames">The chunk's frames, ascending.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <param name="exrOf">A frame's EXR; null when Blender wrote none.</param>
    /// <param name="pngOf">A frame's PNG; null when Blender wrote none.</param>
    /// <param name="archivePath">Where the archive is written.</param>
    /// <param name="annotationsPath">Where the annotations blob is written.</param>
    /// <param name="cancellationToken">Cancels the writing.</param>
    /// <returns>The rows written and the package's label digest.</returns>
    /// <exception cref="RenderAnnotatedFaultException">A node fault: a file missing, an EXR refused, a blob too large.</exception>
    public static (int Rows, string LabelDigest) Collect(
        IReadOnlyList<int> frames, int width, int height,
        Func<int, string?> exrOf, Func<int, string?> pngOf,
        string archivePath, string annotationsPath, CancellationToken cancellationToken)
    {
        using var archiveStream = new FileStream(archivePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var annotationsStream = new FileStream(annotationsPath, FileMode.Create, FileAccess.Write, FileShare.None);
        var archive = new RenderImageArchive(archiveStream);
        var annotations = new RenderAnnotationsWriter(annotationsStream);

        foreach (var frame in frames)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var exrPath = exrOf(frame);
            var pngPath = pngOf(frame);
            if (exrPath == null || pngPath == null)
                throw new RenderAnnotatedFaultException(RenderAnnotatedFault.BLENDER_FAILED);

            var exr = File.ReadAllBytes(exrPath);
            var png = File.ReadAllBytes(pngPath);
            var (row, image) = RenderFrameAnnotator.Annotate(frame, width, height, exr, png);
            var written = annotations.Write(row);
            if (written.Status == RenderAnnotationStatus.OK && image != null)
                archive.Add(written.Image!, image);

            TryDeleteFile(exrPath);
            TryDeleteFile(pngPath);
        }

        archive.Finish();
        annotationsStream.Flush();
        return (annotations.Rows, annotations.PackageDigest);
    }

    /// <summary>
    /// The PNG the File Output node wrote for a frame.
    /// </summary>
    /// <param name="pngDir">The PNG folder.</param>
    /// <param name="frame">The frame.</param>
    /// <returns>Its path; null when there is none.</returns>
    public static string? FindPng(string pngDir, int frame)
    {
        var path = Path.Combine(pngDir, $"{RenderAnnotatedCommandLine.PNG_PREFIX}{frame:D4}.png");
        return File.Exists(path) ? path : null;
    }

    #endregion

    #region Tools

    private RenderAnnotatedBatchData Faulted(RenderAnnotatedBatchData result, string fault, Exception? exception)
    {
        if (exception == null)
            m_logger.LogWarning("{Prefix}: frames {First}..{Last}, fault {Fault}", LOG_PREFIX, result.FirstFrame, result.LastFrame, fault);
        else
            m_logger.LogWarning("{Prefix}: frames {First}..{Last}, fault {Fault} ({Exception})", LOG_PREFIX, result.FirstFrame, result.LastFrame, fault, exception.GetType().Name);

        result.ImagesBlobId = Guid.Empty;
        result.ImagesSha256 = string.Empty;
        result.AnnotationsBlobId = Guid.Empty;
        result.AnnotationsSha256 = string.Empty;
        result.LabelDigest = string.Empty;
        result.Frames = 0;
        result.Fault = fault;
        return result;
    }

    private static async Task<string> Sha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return RenderLabelDigest.Hex(await SHA256.HashDataAsync(stream, cancellationToken));
    }

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // Best effort: the node's temp sweep reclaims it later.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
            // Best effort: the chunk's folder goes at the end.
        }
    }

    #endregion
}
