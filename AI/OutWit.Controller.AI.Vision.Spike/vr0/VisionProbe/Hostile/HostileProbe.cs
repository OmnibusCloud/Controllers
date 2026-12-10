using System.Diagnostics;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Spike.Exr;
using TinyEXR;

namespace OutWit.Controller.AI.Vision.Spike.Hostile;

/// <summary>
/// TinyEXR.NET on hostile files. Every case is read in a child process of its own, under a heap ceiling
/// and a wall-clock timeout, in three profiles:
/// <list type="bullet">
/// <item><c>default</c>: the reader with its default limits;</item>
/// <item><c>tight</c>: the reader with limits set from the task (<see cref="HostileLimits"/>);</item>
/// <item><c>r4</c>: R-4's checks first (<see cref="ExrPreflight"/>), then the reader with the task's limits,
/// then the checks on what was read.</item>
/// </list>
/// A child that runs past the timeout is a hang; one that ends without its line is a crash. Each child
/// reports the outcome, the time the read took and the bytes it allocated.
/// </summary>
internal static class HostileProbe
{
    #region Constants

    private static readonly string[] PROFILES = ["default", "tight", "r4"];

    #endregion

    #region Functions

    public static int Run(ProbeArguments args)
    {
        var folder = args.Required("--in");
        var output = args.Required("--out");
        var timeout = args.Number("--timeout-ms", 20000);
        var heapMegabytes = args.Number("--heap-limit-mb", 4096);
        var profiles = (args.Optional("--profiles") ?? string.Join(",", PROFILES)).Split(',');
        using var cases = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "cases.json")));

        var rows = new List<Dictionary<string, object?>>();
        foreach (var item in cases.RootElement.EnumerateArray())
        {
            var file = item.GetProperty("file").GetString()!;
            var task = item.GetProperty("task");
            var width = task[0].GetInt32();
            var height = task[1].GetInt32();
            foreach (var profile in profiles)
            {
                var row = Child(Path.Combine(folder, file), profile, width, height, timeout, heapMegabytes);
                row["file"] = file;
                row["group"] = item.GetProperty("group").GetString();
                row["expect"] = item.GetProperty("expect").GetString();
                row["bytes"] = item.GetProperty("bytes").GetInt64();
                row["profile"] = profile;
                rows.Add(row);
            }
        }

        var report = new Dictionary<string, object?>
        {
            ["reader"] = "TinyEXR.NET " + typeof(ExrFile).Assembly.GetName().Version,
            ["timeout_ms"] = timeout,
            ["heap_limit_mb"] = heapMegabytes,
            ["profiles"] = profiles.ToDictionary(me => me, me => Summary(rows.Where(r => (string?)r["profile"] == me).ToList())),
            ["rows"] = rows
        };
        File.WriteAllText(output, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        foreach (var profile in profiles)
        {
            var summary = (Dictionary<string, object?>)((Dictionary<string, Dictionary<string, object?>>)report["profiles"]!)[profile];
            Console.WriteLine($"hostile {profile}: {JsonSerializer.Serialize(summary["outcomes"])}, max {summary["max_ms"]} ms, " +
                              $"max {summary["max_allocated_bytes"]} bytes, violations {summary["violation_count"]}");
        }
        return 0;
    }

    public static int RunOne(string[] args)
    {
        var file = args[0];
        var profile = args[1];
        var width = int.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
        var height = int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
        var row = new Dictionary<string, object?>();

        var allocatedBefore = GC.GetTotalAllocatedBytes(true);
        var watch = Stopwatch.StartNew();
        try
        {
            ReaderResult<Image> result;
            switch (profile)
            {
                case "default":
                    result = ExrFile.LoadFromFile(file);
                    break;
                case "tight":
                    result = ExrFile.LoadFromFile(file, HostileLimits.ForTask(width, height));
                    break;
                default:
                    var length = new FileInfo(file).Length;
                    if (length > ExrPreflight.MaxFileBytes(width, height))
                        throw new ExrPreflightException("file_size", $"{length} bytes");
                    var bytes = File.ReadAllBytes(file);
                    row["preflight"] = ExrPreflight.Check(bytes, width, height);
                    result = ExrFile.LoadFromMemory(bytes, HostileLimits.ForTask(width, height));
                    break;
            }

            if (result.IsSuccess && result.Value is Image image)
            {
                row["outcome"] = "read";
                row["parts"] = image.Parts.Count;
                row["channels"] = image.Parts.Sum(me => me.Levels.Sum(level => level.Channels.Count));
                if (profile == "r4")
                    row["after_read"] = AfterRead(image, width, height);
            }
            else
            {
                row["outcome"] = "refused";
                row["stage"] = "reader";
                row["status"] = result.Status.ToString();
                row["error"] = Describe(result.Error);
                if (result.Error is ReaderLimitExceededException limit)
                    row["limit"] = limit.LimitName;
            }
        }
        catch (ExrPreflightException exception)
        {
            row["outcome"] = "refused";
            row["stage"] = "preflight";
            row["word"] = exception.Word;
            row["error"] = exception.Message;
        }
        catch (Exception exception)
        {
            row["outcome"] = "exception";
            row["error"] = Describe(exception);
        }

        row["ms"] = watch.Elapsed.TotalMilliseconds;
        row["allocated_bytes"] = GC.GetTotalAllocatedBytes(true) - allocatedBefore;
        using (var process = Process.GetCurrentProcess())
            row["peak_working_set_bytes"] = process.PeakWorkingSet64;
        Console.WriteLine(JsonSerializer.Serialize(row));
        return 0;
    }

    #endregion

    #region Tools

    private static Dictionary<string, object?> Child(string file, string profile, int width, int height, int timeout, int heapMegabytes)
    {
        var start = new ProcessStartInfo
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        var host = Environment.ProcessPath!;
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            start.FileName = host;
            start.ArgumentList.Add(typeof(HostileProbe).Assembly.Location);
        }
        else
            start.FileName = host;
        foreach (var argument in new[] { "hostile-one", file, profile, width.ToString(System.Globalization.CultureInfo.InvariantCulture), height.ToString(System.Globalization.CultureInfo.InvariantCulture) })
            start.ArgumentList.Add(argument);
        start.Environment["DOTNET_GCHeapHardLimit"] = "0x" + ((long)heapMegabytes << 20).ToString("X");

        var watch = Stopwatch.StartNew();
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        Dictionary<string, object?> row;
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            row = new Dictionary<string, object?> { ["outcome"] = "hang" };
        }
        else
        {
            process.WaitForExit();
            var line = stdout.Result.Split('\n').Select(me => me.Trim()).LastOrDefault(me => me.StartsWith('{'));
            if (line == null)
            {
                row = new Dictionary<string, object?>
                {
                    ["outcome"] = "crash",
                    ["exit_code"] = process.ExitCode,
                    ["stderr"] = Tail(stderr.Result, 600)
                };
            }
            else
            {
                row = JsonSerializer.Deserialize<Dictionary<string, object?>>(line)!;
                row["exit_code"] = process.ExitCode;
            }
        }
        row["wall_ms"] = watch.Elapsed.TotalMilliseconds;
        return row;
    }

    private static string AfterRead(Image image, int width, int height)
    {
        var indexChannels = image.Parts
            .SelectMany(part => part.Levels.SelectMany(level => level.Channels))
            .Where(channel => channel.Name.EndsWith(ExrFrame.INDEX_SUFFIX, StringComparison.Ordinal))
            .ToList();
        if (indexChannels.Count != 1)
            return $"index_missing: {indexChannels.Count} object index channels";
        var index = indexChannels[0];
        if (index.PixelType != PixelType.Float)
            return $"index_missing: object index is {index.PixelType}";
        if (index.SampleCount != (long)width * height)
            return $"size_mismatch: {index.SampleCount} samples";
        return "ok";
    }

    private static Dictionary<string, object?> Summary(List<Dictionary<string, object?>> rows)
    {
        static double Number(object? value) => value is JsonElement element ? element.GetDouble() : Convert.ToDouble(value ?? 0.0, System.Globalization.CultureInfo.InvariantCulture);

        var violations = new List<string>();
        foreach (var row in rows)
        {
            var outcome = row["outcome"]?.ToString();
            var expect = row["expect"]?.ToString();
            var name = row["file"]?.ToString();
            if (outcome is "hang" or "crash")
                violations.Add($"{name}: {outcome}");
            else if (expect == "error" && outcome == "read")
                violations.Add($"{name}: read a file that must be refused");
            else if (expect == "read" && outcome != "read")
                violations.Add($"{name}: refused a valid file ({row.GetValueOrDefault("error")})");
        }

        var measured = rows.Where(me => me.ContainsKey("ms")).ToList();
        return new Dictionary<string, object?>
        {
            ["cases"] = rows.Count,
            ["outcomes"] = rows.GroupBy(me => me["outcome"]?.ToString() ?? "?").ToDictionary(me => me.Key, me => me.Count()),
            ["max_ms"] = measured.Count == 0 ? null : measured.Max(me => Number(me["ms"])),
            ["max_ms_case"] = measured.Count == 0 ? null : measured.MaxBy(me => Number(me["ms"]))?["file"],
            ["max_allocated_bytes"] = measured.Count == 0 ? null : measured.Max(me => Number(me["allocated_bytes"])),
            ["max_allocated_case"] = measured.Count == 0 ? null : measured.MaxBy(me => Number(me["allocated_bytes"]))?["file"],
            ["max_peak_working_set_bytes"] = measured.Count == 0 ? null : measured.Max(me => Number(me["peak_working_set_bytes"])),
            ["max_wall_ms"] = rows.Max(me => Number(me["wall_ms"])),
            ["violation_count"] = violations.Count,
            ["violations"] = violations
        };
    }

    private static string Describe(Exception? exception)
    {
        if (exception == null)
            return "";
        var text = exception.GetType().Name + ": " + exception.Message;
        return text.Length > 300 ? text[..300] : text;
    }

    private static string Tail(string text, int length)
    {
        return text.Length > length ? text[^length..] : text;
    }

    #endregion
}
