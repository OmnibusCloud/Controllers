using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Spike.Exr;

namespace OutWit.Controller.AI.Vision.Spike.Labels;

/// <summary>
/// The RLE encoder on every mask rle_masks.py gave pycocotools: the object index of real frames (read by
/// TinyEXR.NET, as R-4 will read it) and the synthetic index images and binary masks. One JSON line per
/// source, in the shape of rle_masks.py's, for rle_compare.py. Also: the multi-object pass against the
/// one-mask encoder on every object, and the time a 1024x1024 frame takes.
/// </summary>
internal static class RleProbe
{
    #region Constants

    private const int TIMING_REPEAT = 5;

    #endregion

    #region Functions

    public static int Run(ProbeArguments args)
    {
        var output = args.Required("--out");
        var reportPath = args.Required("--report");
        var synthetic = args.Required("--synthetic");
        var report = new Dictionary<string, object?>();
        var timings = new List<Dictionary<string, object?>>();
        var mismatches = new List<string>();
        var sources = 0;
        var masks = 0;

        using (var writer = new StreamWriter(output, false, new System.Text.UTF8Encoding(false)) { NewLine = "\n" })
        {
            foreach (var spec in args.All("--exr"))
            {
                var split = spec.IndexOf('=');
                var name = spec[..split];
                var folder = spec[(split + 1)..];
                foreach (var path in Directory.EnumerateFiles(folder, "f_*.exr").Order(StringComparer.Ordinal))
                {
                    var frame = ExrFrame.Load(path);
                    var index = frame.ObjectIndex();
                    var objects = RleEncoder.Encode(index, frame.Width, frame.Height);
                    masks += objects.Count;
                    sources++;
                    CheckAgainstMasks(index, frame.Width, frame.Height, objects, $"exr/{name}/{Path.GetFileName(path)}", mismatches);
                    Write(writer, $"exr/{name}/{Path.GetFileName(path)}", "exr", frame.Width, frame.Height, objects);
                    if (frame.Width * frame.Height >= 1024 * 1024)
                        timings.Add(Time(index, frame.Width, frame.Height, Path.GetFileName(path), objects.Count));
                }
            }

            var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(synthetic, "manifest.json")));
            foreach (var item in manifest.RootElement.EnumerateArray())
            {
                var file = item.GetProperty("file").GetString()!;
                var kind = item.GetProperty("kind").GetString()!;
                var width = item.GetProperty("width").GetInt32();
                var height = item.GetProperty("height").GetInt32();
                var bytes = File.ReadAllBytes(Path.Combine(synthetic, file));
                IReadOnlyList<RleObject> objects;
                if (kind == "mask")
                    objects = [RleEncoder.EncodeMask(bytes, width, height)];
                else
                {
                    var index = MemoryMarshal.Cast<byte, float>(bytes).ToArray();
                    objects = RleEncoder.Encode(index, width, height);
                    CheckAgainstMasks(index, width, height, objects, "synthetic/" + file, mismatches);
                }
                masks += objects.Count;
                sources++;
                Write(writer, "synthetic/" + file, kind, width, height, objects);
            }
        }

        report["sources"] = sources;
        report["masks"] = masks;
        report["multi_object_vs_one_mask_mismatches"] = mismatches.Count;
        report["mismatch_examples"] = mismatches.Take(10).ToList();
        report["timing_1024"] = timings;
        File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"rle: {sources} sources, {masks} masks, {mismatches.Count} multi/one mismatches");
        return 0;
    }

    #endregion

    #region Tools

    private static void CheckAgainstMasks(float[] index, int width, int height, IReadOnlyList<RleObject> objects, string source, List<string> mismatches)
    {
        var mask = new byte[index.Length];
        foreach (var item in objects)
        {
            for (var i = 0; i < index.Length; i++)
                mask[i] = index[i] == item.Value ? (byte)1 : (byte)0;
            var single = RleEncoder.EncodeMask(mask, width, height);
            if (single.Counts != item.Counts || single.Pixels != item.Pixels || !single.Box.SequenceEqual(item.Box))
                mismatches.Add($"{source} value {item.Value}");
        }
    }

    private static Dictionary<string, object?> Time(float[] index, int width, int height, string name, int objects)
    {
        var samples = new List<double>();
        for (var i = 0; i < TIMING_REPEAT; i++)
        {
            var watch = Stopwatch.StartNew();
            RleEncoder.Encode(index, width, height);
            samples.Add(watch.Elapsed.TotalMilliseconds);
        }
        samples.Sort();
        return new Dictionary<string, object?>
        {
            ["file"] = name,
            ["objects"] = objects,
            ["median_ms"] = samples[samples.Count / 2],
            ["min_ms"] = samples[0]
        };
    }

    private static void Write(StreamWriter writer, string source, string kind, int width, int height, IReadOnlyList<RleObject> objects)
    {
        var row = new Dictionary<string, object?>
        {
            ["source"] = source,
            ["kind"] = kind,
            ["width"] = width,
            ["height"] = height,
            ["objects"] = objects.Select(me => new Dictionary<string, object?>
            {
                ["value"] = me.Value,
                ["pixels"] = me.Pixels,
                ["box"] = me.Box,
                ["counts"] = me.Counts
            }).ToList()
        };
        writer.WriteLine(JsonSerializer.Serialize(row));
    }

    #endregion
}
