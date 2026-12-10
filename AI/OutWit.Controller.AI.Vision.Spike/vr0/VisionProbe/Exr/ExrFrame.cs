using System.Runtime.InteropServices;
using TinyEXR;

namespace OutWit.Controller.AI.Vision.Spike.Exr;

/// <summary>
/// One frame Blender wrote, read whole by TinyEXR.NET: the channels of every part by their full names
/// ("ViewLayer.Combined.R", "ViewLayer.Object Index.X").
/// </summary>
internal sealed class ExrFrame
{
    #region Constants

    public const string INDEX_SUFFIX = ".Object Index.X";

    public const string LEGACY_INDEX_SUFFIX = ".IndexOB.X";

    #endregion

    #region Fields

    private readonly Dictionary<string, ChannelBuffer> m_channels = new(StringComparer.Ordinal);

    #endregion

    #region Constructors

    private ExrFrame(Image image)
    {
        var first = image.Parts[0].GetLevel(0, 0);
        Width = checked((int)first.Width);
        Height = checked((int)first.Height);
        foreach (var part in image.Parts)
        {
            foreach (var channel in part.GetLevel(0, 0).Channels)
                m_channels[channel.Name] = channel;
        }
    }

    #endregion

    #region Functions

    public static ExrFrame Load(string path, ReaderOptions? options = null)
    {
        var load = ExrFile.LoadFromFile(path, options);
        if (!load.IsSuccess || load.Value is not Image image)
            throw new InvalidDataException($"TinyEXR.NET: {load.Status} {load.Error?.Message}");
        return new ExrFrame(image);
    }

    public string? Find(string suffix, string? excludedPrefix = null)
    {
        return m_channels.Keys
            .Where(me => me.EndsWith(suffix, StringComparison.Ordinal))
            .Where(me => excludedPrefix == null || !me.StartsWith(excludedPrefix, StringComparison.Ordinal))
            .OrderBy(me => me, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    public ChannelBuffer Channel(string name)
    {
        return m_channels[name];
    }

    /// <summary>
    /// The object index channel widened to float32, row by row from the top.
    /// </summary>
    public float[] ObjectIndex()
    {
        var name = Find(INDEX_SUFFIX) ?? Find(LEGACY_INDEX_SUFFIX)
            ?? throw new InvalidDataException("no object index channel");
        return Widen(m_channels[name]);
    }

    public static float[] Widen(ChannelBuffer channel)
    {
        var data = channel.Data;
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
                throw new InvalidDataException($"pixel type {channel.PixelType}");
        }
    }

    #endregion

    #region Properties

    public int Width { get; }

    public int Height { get; }

    public IEnumerable<string> ChannelNames => m_channels.Keys;

    #endregion
}
