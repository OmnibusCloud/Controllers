using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Spike.Exr;

namespace OutWit.Controller.AI.Vision.Spike.Png;

/// <summary>
/// The fallback (B) on real frames: each EXR read by TinyEXR.NET, its view layer's Combined converted to
/// 8-bit sRGB (Standard) and written as a PNG. The PNG of the default level goes to the output folder
/// for png_compare.py; every step is timed, and the PNG's size is measured at three zlib levels.
/// </summary>
internal static class PngProbe
{
    #region Constants

    private static readonly CompressionLevel[] LEVELS =
        [CompressionLevel.Fastest, CompressionLevel.Optimal, CompressionLevel.SmallestSize];

    #endregion

    #region Functions

    public static int Run(ProbeArguments args)
    {
        var input = args.Required("--in");
        var output = args.Required("--out");
        var reportPath = args.Required("--report");
        var repeat = args.Number("--repeat", 5);
        Directory.CreateDirectory(output);

        var frames = new List<Dictionary<string, object?>>();
        foreach (var path in Directory.EnumerateFiles(input, "f_*.exr").Order(StringComparer.Ordinal))
            frames.Add(Frame(path, output, repeat));

        var report = new Dictionary<string, object?>
        {
            ["frames"] = frames,
            ["reader"] = "TinyEXR.NET " + typeof(TinyEXR.ExrFile).Assembly.GetName().Version
        };
        File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"png: {frames.Count} frames -> {output}");
        return 0;
    }

    #endregion

    #region Tools

    private static Dictionary<string, object?> Frame(string path, string output, int repeat)
    {
        var read = new List<double>();
        var convert = new List<double>();
        var encode = LEVELS.ToDictionary(me => me, _ => new List<double>());
        var sizes = new Dictionary<string, object?>();
        byte[]? optimal = null;
        var width = 0;
        var height = 0;
        string? source = null;

        for (var i = 0; i < repeat; i++)
        {
            var watch = Stopwatch.StartNew();
            var frame = ExrFrame.Load(path);
            read.Add(watch.Elapsed.TotalMilliseconds);

            var red = frame.Find(".Combined.R", "Composite.") ?? throw new InvalidDataException("no Combined.R");
            var prefix = red[..^2];
            source = prefix;
            width = frame.Width;
            height = frame.Height;
            watch.Restart();
            var rgb = SrgbConverter.ToRgb(frame.Channel(prefix + ".R"), frame.Channel(prefix + ".G"), frame.Channel(prefix + ".B"), width * height);
            convert.Add(watch.Elapsed.TotalMilliseconds);

            foreach (var level in LEVELS)
            {
                watch.Restart();
                var png = PngWriter.Encode(rgb, width, height, level);
                encode[level].Add(watch.Elapsed.TotalMilliseconds);
                sizes[level.ToString()] = png.Length;
                if (level == CompressionLevel.Optimal)
                    optimal = png;
            }
        }

        var name = Path.GetFileNameWithoutExtension(path) + ".png";
        File.WriteAllBytes(Path.Combine(output, name), optimal!);
        return new Dictionary<string, object?>
        {
            ["file"] = Path.GetFileName(path),
            ["source_channels"] = source,
            ["width"] = width,
            ["height"] = height,
            ["read_ms"] = Median(read),
            ["convert_ms"] = Median(convert),
            ["encode_ms"] = encode.ToDictionary(me => me.Key.ToString(), me => Median(me.Value)),
            ["png_bytes"] = sizes
        };
    }

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    #endregion
}
