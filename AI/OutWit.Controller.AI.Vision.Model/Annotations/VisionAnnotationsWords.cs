namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// The words <see cref="VisionAnnotationsReader"/> refuses a <c>render-annotations/1</c> blob or row
/// with: each names the first rule of the format that the blob or the row breaks. They describe what
/// a node returned, never where it ran. A host that refuses a result for one of them counts the
/// result as refused for its content (<see cref="VisionRunWords.CONTENT"/>), or as unreadable for
/// <see cref="BLOB_TOO_LARGE"/> and <see cref="LINE_FEED"/> (<see cref="VisionRunWords.UNREADABLE"/>).
/// </summary>
public static class VisionAnnotationsWords
{
    #region Constants

    /// <summary>Blob: larger than 64 MiB.</summary>
    public const string BLOB_TOO_LARGE = "blob_too_large";

    /// <summary>Blob: not empty and not ended by a line feed.</summary>
    public const string LINE_FEED = "line_feed";

    /// <summary>Blob: its rows are not exactly the chunk's frames, once each, in frame order.</summary>
    public const string FRAMES = "frames";

    /// <summary>Blob: the package digest the result claims is not the one its rows give.</summary>
    public const string PACKAGE_DIGEST = "package_digest";

    /// <summary>Row: its line, line feed included, is over 1 MiB.</summary>
    public const string ROW_TOO_LARGE = "row_too_large";

    /// <summary>Row: not one JSON object in UTF-8.</summary>
    public const string NOT_JSON = "not_json";

    /// <summary>Row: its keys, its index's or an object's are not the format's, in the format's order, once each.</summary>
    public const string KEYS = "keys";

    /// <summary>Row: <c>schema</c> is not <c>render-annotations/1</c>.</summary>
    public const string SCHEMA = "schema";

    /// <summary>Row: <c>frame</c>, <c>width</c> or <c>height</c> is not an integer, or the size is not positive.</summary>
    public const string NUMBER = "number";

    /// <summary>Row: <c>status</c> is not one of Render's row statuses.</summary>
    public const string STATUS = "status";

    /// <summary>Row: the index is not a flag, ascending distinct integers in 0..32,767 and a background count within the frame.</summary>
    public const string INDEX = "index";

    /// <summary>Row: the objects are not by ascending distinct <c>pass_index</c> in 1..32,767 with a count, a box of four integers and a text each, or are more than 4,096, or an ok row's values are not its background and its objects.</summary>
    public const string OBJECTS = "objects";

    /// <summary>Row: an ok row's image is not its frame's entry with a SHA-256, or a texts' type is wrong.</summary>
    public const string IMAGE = "image";

    /// <summary>Row: a row that is not ok has an image or objects, or an index its status does not read.</summary>
    public const string STATUS_FIELDS = "status_fields";

    /// <summary>Row: an object's RLE is not one pycocotools writes for a mask of the frame.</summary>
    public const string RLE = "rle";

    /// <summary>Row: an object's pixel count is not its mask's, or its mask is empty.</summary>
    public const string PIXELS = "pixels";

    /// <summary>Row: an object's box is not its mask's.</summary>
    public const string BOX = "box";

    /// <summary>Row: two objects' masks overlap, or the background and the objects do not cover the frame.</summary>
    public const string COVERAGE = "coverage";

    /// <summary>Row: <c>label_digest</c> is not the digest of the row's labels.</summary>
    public const string DIGEST = "digest";

    /// <summary>Every word of a blob, in the order the reader checks them.</summary>
    public static readonly IReadOnlyList<string> BLOB = [BLOB_TOO_LARGE, LINE_FEED, FRAMES, PACKAGE_DIGEST];

    /// <summary>Every word of a row, in the order the reader checks them.</summary>
    public static readonly IReadOnlyList<string> ROW =
    [
        ROW_TOO_LARGE, NOT_JSON, KEYS, SCHEMA, NUMBER, STATUS, INDEX, OBJECTS, IMAGE, STATUS_FIELDS, RLE, PIXELS, BOX, COVERAGE, DIGEST
    ];

    #endregion
}
