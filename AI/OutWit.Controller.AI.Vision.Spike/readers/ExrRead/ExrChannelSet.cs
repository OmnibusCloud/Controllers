namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// What a reader read from one file: its size, its compression, the names of all its channels,
/// and the values of the channels that were asked for, widened to float32, by the suffix asked.
/// </summary>
internal sealed class ExrChannelSet
{
    #region Properties

    public int Width { get; init; }

    public int Height { get; init; }

    public string Compression { get; init; } = "";

    public List<string> ChannelNames { get; init; } = [];

    public Dictionary<string, string> PixelTypes { get; init; } = [];

    public Dictionary<string, float[]> Values { get; init; } = [];

    #endregion
}
