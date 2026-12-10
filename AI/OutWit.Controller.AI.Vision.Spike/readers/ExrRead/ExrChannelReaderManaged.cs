using System.Runtime.InteropServices;
using TinyEXR;

namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// TinyEXR.NET: a managed port of tinyexr (MIT, with tinyexr's BSD-3-Clause notices), no native code.
/// </summary>
internal sealed class ExrChannelReaderManaged : IExrChannelReader
{
    #region IExrChannelReader

    public ExrChannelSet Read(string path, IReadOnlyList<string> suffixes)
    {
        ReaderResult<Image> load = ExrFile.LoadFromFile(path);
        if (!load.IsSuccess || load.Value is not Image image)
            throw new InvalidOperationException($"TinyEXR.NET: {load.Status} {load.Error?.Message}");

        Part part = image.Parts[0];
        PartLevel level = part.GetLevel(0, 0);
        var set = new ExrChannelSet
        {
            Width = (int)level.Width,
            Height = (int)level.Height,
            Compression = part.Header.Compression.ToString().ToUpperInvariant()
        };

        foreach (ChannelBuffer channel in level.Channels)
        {
            set.ChannelNames.Add(channel.Name);
            set.PixelTypes[channel.Name] = channel.PixelType.ToString().ToLowerInvariant();

            var suffix = suffixes.FirstOrDefault(me => channel.Name.EndsWith(me, StringComparison.Ordinal));
            if (suffix != null)
                set.Values[suffix] = Widen(channel);
        }

        return set;
    }

    #endregion

    #region Tools

    private static float[] Widen(ChannelBuffer channel)
    {
        ReadOnlySpan<byte> data = channel.Data;
        switch (channel.PixelType)
        {
            case PixelType.Float:
                return MemoryMarshal.Cast<byte, float>(data).ToArray();

            case PixelType.Half:
            {
                var halves = MemoryMarshal.Cast<byte, Half>(data);
                var values = new float[halves.Length];
                for (var i = 0; i < halves.Length; i++)
                    values[i] = (float)halves[i];
                return values;
            }

            case PixelType.UInt:
            {
                var integers = MemoryMarshal.Cast<byte, uint>(data);
                var values = new float[integers.Length];
                for (var i = 0; i < integers.Length; i++)
                    values[i] = integers[i];
                return values;
            }

            default:
                throw new InvalidOperationException($"TinyEXR.NET: pixel type {channel.PixelType}");
        }
    }

    #endregion

    #region Properties

    public string Name => "tinyexr-net-managed";

    public string Describe => "TinyEXR.NET " + typeof(ExrFile).Assembly.GetName().Version;

    #endregion
}
