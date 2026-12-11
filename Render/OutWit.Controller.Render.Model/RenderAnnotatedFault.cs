namespace OutWit.Controller.Render.Model;

/// <summary>
/// The node faults of <c>Render.FrameBatch.Annotated</c>, as <see cref="RenderAnnotatedBatchData.Fault"/>
/// carries them: words, never a path or a message. A result with a fault has no blobs and no rows; its
/// chunk has no answer.
/// </summary>
public static class RenderAnnotatedFault
{
    #region Constants

    /// <summary>
    /// The scene or one of its attachments did not download.
    /// </summary>
    public const string DOWNLOAD_FAILED = "download_failed";

    /// <summary>
    /// Blender exited with an error, refused the configuration, or wrote fewer files than the chunk has frames.
    /// </summary>
    public const string BLENDER_FAILED = "blender_failed";

    /// <summary>
    /// The scene renders more than one view layer (or none), or a frame has no object index channel, or more
    /// than one, or one that is not float.
    /// </summary>
    public const string INDEX_MISSING = "index_missing";

    /// <summary>
    /// A frame's EXR failed the checks before the reader, or the reader refused it within its limits.
    /// </summary>
    public const string EXR_UNREADABLE = "exr_unreadable";

    /// <summary>
    /// The archive of the PNGs would be larger than 256 MiB, or hold more entries than a zip without its
    /// 64-bit extensions can.
    /// </summary>
    public const string ARCHIVE_TOO_LARGE = "archive_too_large";

    /// <summary>
    /// The annotations blob would be larger than 64 MiB.
    /// </summary>
    public const string ANNOTATIONS_TOO_LARGE = "annotations_too_large";

    /// <summary>
    /// A result blob did not upload.
    /// </summary>
    public const string UPLOAD_FAILED = "upload_failed";

    #endregion

    #region Properties

    /// <summary>
    /// Every fault word, in the order the README lists them.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        DOWNLOAD_FAILED, BLENDER_FAILED, INDEX_MISSING, EXR_UNREADABLE, ARCHIVE_TOO_LARGE, ANNOTATIONS_TOO_LARGE, UPLOAD_FAILED
    ];

    #endregion
}
