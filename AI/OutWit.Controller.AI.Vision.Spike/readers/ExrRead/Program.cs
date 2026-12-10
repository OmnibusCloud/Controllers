using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// Reads every EXR that has a reference beside it (x.ref.json and its x.N.f32 files, written by
/// the passes experiment from the reference OpenEXR library) with each reader, holds what each
/// reader gives to the reference, and times the 1024x1024 files.
/// <para>
/// ExrRead --files &lt;folder&gt; [--files &lt;folder&gt; ...] --out &lt;results.json&gt; [--repeat N] [--runner name]
/// </para>
/// </summary>
internal static class Program
{
    #region Constants

    private static readonly string[] SUFFIXES =
        [".Combined.R", ".Combined.G", ".Combined.B", ".Combined.A", ".Object Index.X", ".IndexOB.X"];

    private const string LARGE_PREFIX = "large_";

    #endregion

    #region Functions

    public static int Main(string[] args)
    {
        var folders = Values(args, "--files");
        var output = Values(args, "--out").Single();
        var repeat = int.Parse(Values(args, "--repeat").DefaultIfEmpty("10").First());
        var runner = Values(args, "--runner").DefaultIfEmpty(RuntimeInformation.RuntimeIdentifier).First();

        var readers = new IExrChannelReader[]
        {
            new ExrChannelReaderManaged(),
            new ExrChannelReaderNative(),
            new ExrChannelReaderMagick()
        };

        var files = folders
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.ref.json", SearchOption.AllDirectories)
                .Select(path => (Root: folder, Path: path)))
            .OrderBy(me => me.Path, StringComparer.Ordinal)
            .ToList();

        var results = new Dictionary<string, object?>
        {
            ["runner"] = runner,
            ["rid"] = RuntimeInformation.RuntimeIdentifier,
            ["os"] = RuntimeInformation.OSDescription,
            ["framework"] = RuntimeInformation.FrameworkDescription,
            ["repeat"] = repeat,
            ["readers"] = readers.ToDictionary(me => me.Name, Describe),
            ["files"] = files.Select(me => Check(me.Root, me.Path, readers, repeat)).ToList()
        };

        File.WriteAllText(output, JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{files.Count} files, {readers.Length} readers: {output}");
        return 0;
    }

    #endregion

    #region Tools

    private static string Describe(IExrChannelReader reader)
    {
        try
        {
            return reader.Describe;
        }
        catch (Exception exception)
        {
            return "unavailable: " + exception.GetType().Name + ": " + exception.Message;
        }
    }

    private static Dictionary<string, object?> Check(string root, string referencePath, IExrChannelReader[] readers, int repeat)
    {
        using var reference = JsonDocument.Parse(File.ReadAllText(referencePath));
        var folder = Path.GetDirectoryName(referencePath)!;
        var exrPath = referencePath[..^".ref.json".Length] + ".exr";

        var expected = new Dictionary<string, float[]>();
        foreach (var channel in reference.RootElement.GetProperty("channels").EnumerateObject())
        {
            var suffix = SUFFIXES.FirstOrDefault(me => channel.Name.EndsWith(me, StringComparison.Ordinal));
            if (suffix == null)
                continue;
            var raw = File.ReadAllBytes(Path.Combine(folder, channel.Value.GetProperty("raw").GetString()!));
            expected[suffix] = MemoryMarshal.Cast<byte, float>(raw).ToArray();
        }

        var entry = new Dictionary<string, object?>
        {
            ["file"] = Path.GetFileName(exrPath),
            ["path"] = Path.GetRelativePath(root, exrPath).Replace('\\', '/'),
            ["bytes"] = new FileInfo(exrPath).Length,
            ["reference_channels"] = expected.Keys.ToList()
        };

        foreach (var reader in readers)
            entry[reader.Name] = CheckReader(reader, exrPath, expected, repeat);

        return entry;
    }

    private static Dictionary<string, object?> CheckReader(
        IExrChannelReader reader, string exrPath, Dictionary<string, float[]> expected, int repeat)
    {
        var result = new Dictionary<string, object?>();
        ExrChannelSet set;
        var watch = Stopwatch.StartNew();
        try
        {
            set = reader.Read(exrPath, SUFFIXES);
        }
        catch (Exception exception)
        {
            result["ok"] = false;
            result["error"] = exception.GetType().Name + ": " + exception.Message;
            return result;
        }

        result["ok"] = true;
        result["first_read_ms"] = watch.Elapsed.TotalMilliseconds;
        result["width"] = set.Width;
        result["height"] = set.Height;
        result["compression"] = set.Compression;
        result["channel_count"] = set.ChannelNames.Count;
        result["pixel_types"] = set.PixelTypes
            .Where(me => SUFFIXES.Any(suffix => me.Key.EndsWith(suffix, StringComparison.Ordinal)) || me.Key is "layers" or "parts")
            .ToDictionary(me => me.Key, me => me.Value);

        var channels = new Dictionary<string, object?>();
        foreach (var (suffix, values) in expected)
        {
            if (!set.Values.TryGetValue(suffix, out var actual))
            {
                channels[suffix] = "not given";
                continue;
            }
            channels[suffix] = Compare(values, actual);
        }
        result["channels"] = channels;
        result["exact"] = expected.Count > 0 && channels.Values.All(me => me is Dictionary<string, object?> c && (bool)c["bit_equal"]!);

        if (Path.GetFileName(exrPath).StartsWith(LARGE_PREFIX, StringComparison.Ordinal))
            result["timing_ms"] = Time(reader, exrPath, repeat);

        return result;
    }

    private static Dictionary<string, object?> Compare(float[] expected, float[] actual)
    {
        if (expected.Length != actual.Length)
            return new Dictionary<string, object?> { ["bit_equal"] = false, ["length"] = $"{actual.Length} for {expected.Length}" };

        var differ = 0L;
        var maxDelta = 0.0;
        for (var i = 0; i < expected.Length; i++)
        {
            if (BitConverter.SingleToInt32Bits(expected[i]) == BitConverter.SingleToInt32Bits(actual[i]))
                continue;
            differ++;
            var delta = Math.Abs((double)expected[i] - actual[i]);
            if (double.IsNaN(delta) || delta > maxDelta)
                maxDelta = double.IsNaN(delta) ? double.PositiveInfinity : delta;
        }

        return new Dictionary<string, object?>
        {
            ["bit_equal"] = differ == 0,
            ["values_differ"] = differ,
            ["max_abs_delta"] = maxDelta
        };
    }

    private static Dictionary<string, object?> Time(IExrChannelReader reader, string exrPath, int repeat)
    {
        reader.Read(exrPath, SUFFIXES);
        var samples = new List<double>();
        for (var i = 0; i < repeat; i++)
        {
            var watch = Stopwatch.StartNew();
            reader.Read(exrPath, SUFFIXES);
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }

        samples.Sort();
        return new Dictionary<string, object?>
        {
            ["median"] = samples[samples.Count / 2],
            ["min"] = samples[0],
            ["max"] = samples[^1]
        };
    }

    private static List<string> Values(string[] args, string name)
    {
        var values = new List<string>();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == name)
                values.Add(args[i + 1]);
        }
        return values;
    }

    #endregion
}
