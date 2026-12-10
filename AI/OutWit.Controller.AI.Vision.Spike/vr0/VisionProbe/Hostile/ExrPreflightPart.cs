namespace OutWit.Controller.AI.Vision.Spike.Hostile;

/// <summary>
/// What <see cref="ExrPreflight"/> read from one part's header.
/// </summary>
internal sealed class ExrPreflightPart
{
    #region Properties

    public List<ExrPreflightChannel> Channels { get; set; } = [];

    public int Compression { get; set; } = -1;

    public (int, int, int, int)? DataWindow { get; set; }

    public (int, int, int, int)? DisplayWindow { get; set; }

    public int LineOrder { get; set; } = -1;

    public string? Name { get; set; }

    public string? Type { get; set; }

    public int? ChunkCount { get; set; }

    public int Lines { get; set; }

    public int Chunks { get; set; }

    public int BytesPerPixel => Channels.Sum(me => me.Bytes);

    #endregion
}
