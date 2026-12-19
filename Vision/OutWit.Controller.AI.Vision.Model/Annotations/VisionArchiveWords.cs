namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// The words <see cref="VisionImageArchiveChecker"/> refuses an images archive with: each names the
/// first rule of the archive's format that the archive breaks. A host that refuses a result for
/// one of them counts it as refused for its content (<see cref="VisionRunWords.CONTENT"/>).
/// </summary>
public static class VisionArchiveWords
{
    #region Constants

    /// <summary>The archive is larger than 256 MiB.</summary>
    public const string TOO_LARGE = "archive_too_large";

    /// <summary>No end record where a zip without a comment has it, one that names another disk, or a central directory that does not end at it.</summary>
    public const string NOT_A_ZIP = "not_a_zip";

    /// <summary>An entry of the central directory is not as the format writes it: not stored, a time, flags, an extra field, a comment, attributes, or a version other than the format's.</summary>
    public const string CENTRAL_ENTRY = "central_entry";

    /// <summary>An entry's local header is not as the format writes it, or does not match its central entry.</summary>
    public const string LOCAL_ENTRY = "local_entry";

    /// <summary>The entries do not follow each other from the archive's first byte up to the central directory.</summary>
    public const string LAYOUT = "layout";

    /// <summary>An entry's name is not <c>images/frame_&lt;frame, 9 digits&gt;.png</c>.</summary>
    public const string ENTRY_NAME = "entry_name";

    /// <summary>The entries are not exactly the images of the chunk's <c>ok</c> rows, once each, in frame order.</summary>
    public const string ENTRIES = "entries";

    /// <summary>An entry's bytes do not give the CRC-32 its headers name.</summary>
    public const string ENTRY_CRC = "entry_crc";

    /// <summary>An entry's bytes do not give the SHA-256 its row names.</summary>
    public const string IMAGE_DIGEST = "image_digest";

    /// <summary>An entry does not start with the PNG signature.</summary>
    public const string PNG_SIGNATURE = "png_signature";

    /// <summary>A PNG's chunks are not well formed: a length past the file, a type that is not four letters, a CRC, IHDR not first, the image data not in one run, IEND not last, or bytes after it.</summary>
    public const string PNG_STRUCTURE = "png_structure";

    /// <summary>A PNG keeps a chunk the filter drops: only IHDR, IDAT, IEND, sRGB, gAMA, cHRM and pHYs are kept.</summary>
    public const string PNG_CHUNK = "png_chunk";

    /// <summary>A PNG is not a non-interlaced 8-bit RGB image.</summary>
    public const string PNG_FORMAT = "png_format";

    /// <summary>A PNG is not the task's resolution.</summary>
    public const string PNG_SIZE = "png_size";

    /// <summary>Every word, in the order the checker checks them.</summary>
    public static readonly IReadOnlyList<string> ALL =
    [
        TOO_LARGE, NOT_A_ZIP, CENTRAL_ENTRY, LOCAL_ENTRY, LAYOUT, ENTRY_NAME, ENTRIES, ENTRY_CRC, IMAGE_DIGEST, PNG_SIGNATURE, PNG_STRUCTURE, PNG_CHUNK,
        PNG_FORMAT, PNG_SIZE
    ];

    #endregion
}
