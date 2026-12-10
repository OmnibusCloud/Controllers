using System.Text;

namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// tinyexr 1.0.13 (BSD-3-Clause, with miniz) through P/Invoke, a native build per platform; single-part
/// and multipart files.
/// </summary>
internal sealed class ExrChannelReaderNative : IExrChannelReader
{
    #region Constants

    private static readonly string[] COMPRESSIONS =
        ["NONE", "RLE", "ZIPS", "ZIP", "PIZ", "PXR24", "B44", "B44A", "DWAA", "DWAB"];

    private static readonly string[] PIXEL_TYPES = ["uint", "half", "float"];

    #endregion

    #region IExrChannelReader

    public ExrChannelSet Read(string path, IReadOnlyList<string> suffixes)
    {
        var error = new byte[512];
        var code = TinyExrNativeMethods.Open(Encoding.UTF8.GetBytes(path + "\0"), out var handle, error, error.Length);
        if (code != 0 || handle == IntPtr.Zero)
            throw new InvalidOperationException($"tinyexr: {code} {Text(error)}");

        try
        {
            var compression = TinyExrNativeMethods.Compression(handle);
            var set = new ExrChannelSet
            {
                Width = TinyExrNativeMethods.Width(handle),
                Height = TinyExrNativeMethods.Height(handle),
                Compression = compression >= 0 && compression < COMPRESSIONS.Length ? COMPRESSIONS[compression] : compression.ToString()
            };

            set.PixelTypes["parts"] = TinyExrNativeMethods.PartCount(handle).ToString();
            var count = TinyExrNativeMethods.ChannelCount(handle);
            var name = new byte[512];
            for (var index = 0; index < count; index++)
            {
                var type = TinyExrNativeMethods.ChannelName(handle, index, name, name.Length);
                var channel = Text(name);
                set.ChannelNames.Add(channel);
                set.PixelTypes[channel] = type >= 0 && type < PIXEL_TYPES.Length ? PIXEL_TYPES[type] : type.ToString();

                var suffix = suffixes.FirstOrDefault(me => channel.EndsWith(me, StringComparison.Ordinal));
                if (suffix == null)
                    continue;

                var values = new float[(long)set.Width * set.Height];
                var read = TinyExrNativeMethods.ChannelRead(handle, index, values, values.LongLength);
                if (read != 0)
                    throw new InvalidOperationException($"tinyexr: channel {channel} read {read}");
                set.Values[suffix] = values;
            }

            return set;
        }
        finally
        {
            TinyExrNativeMethods.Close(handle);
        }
    }

    #endregion

    #region Tools

    private static string Text(byte[] buffer)
    {
        var end = Array.IndexOf(buffer, (byte)0);
        return Encoding.UTF8.GetString(buffer, 0, end < 0 ? buffer.Length : end);
    }

    #endregion

    #region Properties

    public string Name => "tinyexr-native";

    public string Describe => "tinyexr 1.0.13 via P/Invoke (vxexr shim)";

    #endregion
}
