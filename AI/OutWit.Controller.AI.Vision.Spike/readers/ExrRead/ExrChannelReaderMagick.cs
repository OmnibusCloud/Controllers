using ImageMagick;

namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// Magick.NET (Apache-2.0) over ImageMagick's EXR coder, with its native library per platform.
/// ImageMagick reads an EXR as one RGBA image: what it gives is reported under "R", "G", "B" and
/// "A", and held to the Combined pass. It has no other channels to give.
/// </summary>
internal sealed class ExrChannelReaderMagick : IExrChannelReader
{
    #region Constants

    private static readonly Dictionary<PixelChannel, string> NAMES = new()
    {
        [PixelChannel.Red] = "R",
        [PixelChannel.Green] = "G",
        [PixelChannel.Blue] = "B",
        [PixelChannel.Alpha] = "A"
    };

    #endregion

    #region Fields

    private readonly Dictionary<string, int> m_layers = [];

    #endregion

    #region IExrChannelReader

    public ExrChannelSet Read(string path, IReadOnlyList<string> suffixes)
    {
        // How many images ImageMagick sees in the file: counted once a file, outside the timed reads.
        if (!m_layers.TryGetValue(path, out var layers))
        {
            using var collection = new MagickImageCollection(path);
            layers = collection.Count;
            m_layers[path] = layers;
        }

        using var image = new MagickImage(path);
        var set = new ExrChannelSet
        {
            Width = (int)image.Width,
            Height = (int)image.Height,
            Compression = image.Compression.ToString().ToUpperInvariant()
        };
        set.PixelTypes["layers"] = layers.ToString();

        var channels = image.Channels.ToList();
        foreach (var channel in channels)
            set.ChannelNames.Add(NAMES.TryGetValue(channel, out var name) ? name : channel.ToString());

        using var pixels = image.GetPixelsUnsafe();
        var values = pixels.ToArray() ?? throw new InvalidOperationException("Magick.NET: no pixels");
        var stride = channels.Count;
        var count = set.Width * set.Height;
        var scale = (float)Quantum.Max;

        for (var c = 0; c < channels.Count; c++)
        {
            if (!NAMES.TryGetValue(channels[c], out var name))
                continue;

            var suffix = suffixes.FirstOrDefault(me => me.EndsWith("." + name, StringComparison.Ordinal) && me.Contains(".Combined.", StringComparison.Ordinal));
            if (suffix == null)
                continue;

            var channel = new float[count];
            for (var i = 0; i < count; i++)
                channel[i] = values[(i * stride) + c] / scale;
            set.Values[suffix] = channel;
        }

        return set;
    }

    #endregion

    #region Properties

    public string Name => "magick-net";

    public string Describe => "Magick.NET " + typeof(MagickImage).Assembly.GetName().Version + "; delegates: " + MagickNET.Delegates;

    #endregion
}
