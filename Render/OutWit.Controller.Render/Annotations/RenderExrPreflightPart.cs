namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// What <see cref="RenderExrPreflight"/> read from one part's header.
/// </summary>
internal sealed class RenderExrPreflightPart
{
    #region Properties

    /// <summary>
    /// The part's channels.
    /// </summary>
    public List<RenderExrPreflightChannel> Channels { get; set; } = [];

    /// <summary>
    /// The part's codec, as OpenEXR numbers it; -1 until read.
    /// </summary>
    public int Compression { get; set; } = -1;

    /// <summary>
    /// The data window: (xMin, yMin, xMax, yMax).
    /// </summary>
    public (int, int, int, int)? DataWindow { get; set; }

    /// <summary>
    /// The display window: (xMin, yMin, xMax, yMax).
    /// </summary>
    public (int, int, int, int)? DisplayWindow { get; set; }

    /// <summary>
    /// The line order; -1 until read.
    /// </summary>
    public int LineOrder { get; set; } = -1;

    /// <summary>
    /// The part's name (multipart files only).
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The part's type (multipart files only).
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// The chunk count the header declares (multipart files only).
    /// </summary>
    public int? ChunkCount { get; set; }

    /// <summary>
    /// The scan lines of one chunk, by the codec.
    /// </summary>
    public int Lines { get; set; }

    /// <summary>
    /// The chunks the part must have for the task's height and its codec.
    /// </summary>
    public int Chunks { get; set; }

    /// <summary>
    /// The bytes of one pixel over all the part's channels.
    /// </summary>
    public int BytesPerPixel => Channels.Sum(me => me.Bytes);

    #endregion
}
