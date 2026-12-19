using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The exports of the golden set as the tests of both paths make and report them: the pool's
/// accepted items run again fresh and exported, as many at once as the run's degree says; the
/// counts, times and sizes of a set of exports in words; the fields an export adds to a row for the
/// comparison of the platforms; and the check that no kept message holds an absolute path, a
/// folder of the machine or the user's name, made apart from the normalisation it checks.
/// </summary>
internal static partial class ProofLeanGoldenExports
{
    #region Constants

    /// <summary>How many accepted items of the pool are exported (in the items' order); none: all.</summary>
    public const string POOL_EXPORTS_VARIABLE = "PROOF_LEAN_POOL_EXPORTS";

    #endregion

    #region Functions

    /// <summary>
    /// Runs items again in fresh processes that write their modules, and exports each accepted one.
    /// </summary>
    /// <param name="setup">The profile with the controller's module.</param>
    /// <param name="items">The items, by id.</param>
    /// <param name="degree">How many at once, at most.</param>
    /// <param name="seconds">The run's wall-clock seconds.</param>
    /// <returns>The exports, by id, each with its run again.</returns>
    public static IReadOnlyDictionary<string, ProofLeanExportResult> Again(ProofLeanSetup setup, IReadOnlyList<ProofLeanGoldenItem> items, int degree, out double seconds)
    {
        var exports = new ConcurrentDictionary<string, ProofLeanExportResult>(StringComparer.Ordinal);
        var watch = Stopwatch.StartNew();
        var done = 0;
        Parallel.ForEach(items, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, degree) }, item =>
        {
            try
            {
                exports[item.Id] = ProofCheckExports.Again(setup, item.Item!);
            }
            finally
            {
                ProofLeanGolden.Remove(item.Item!.Folder);
            }

            if (Interlocked.Increment(ref done) % 50 == 0)
                TestContext.Progress.WriteLine($"exported again: {done} in {watch.Elapsed.TotalSeconds:F0} s");
        });

        seconds = watch.Elapsed.TotalSeconds;
        return exports;
    }

    /// <summary>How many accepted items of the pool to export: the variable's number, else all.</summary>
    /// <returns>The count; 0: all.</returns>
    public static int PoolLimit()
    {
        return int.TryParse(Environment.GetEnvironmentVariable(POOL_EXPORTS_VARIABLE), out var limit) && limit > 0 ? limit : 0;
    }

    /// <summary>A set of exports in words: by outcome, the exporter's seconds and the export's size.</summary>
    /// <param name="exports">The exports.</param>
    /// <returns>The text.</returns>
    public static string Describe(IReadOnlyCollection<ProofLeanExportResult> exports)
    {
        var seconds = exports.Where(export => export.Seconds > 0).Select(export => export.Seconds).Order().ToList();
        var bytes = exports.Where(export => export.Bytes > 0).Select(export => export.Bytes).Order().ToList();
        var peaks = exports.Where(export => export.PeakMemory > 0).Select(export => export.PeakMemory).Order().ToList();
        var text = $"{exports.Count} exports: " + ProofLeanGolden.Counts(exports.Select(export => export.Outcome.ToString()));
        if (seconds.Count > 0)
            text += string.Create(CultureInfo.InvariantCulture, $"; the exporter's seconds: median {seconds[seconds.Count / 2]:F1}, 90th percentile {seconds[seconds.Count * 9 / 10]:F1}, most {seconds[^1]:F1}");

        if (bytes.Count > 0)
            text += string.Create(CultureInfo.InvariantCulture, $"; MB: median {bytes[bytes.Count / 2] / 1e6:F1}, most {bytes[^1] / 1e6:F1}");

        if (peaks.Count > 0)
            text += string.Create(CultureInfo.InvariantCulture, $"; the exporter's peak memory, MiB: median {peaks[peaks.Count / 2] >> 20}, most {peaks[^1] >> 20}");

        return text;
    }

    /// <summary>The fields an export adds to a row.</summary>
    /// <param name="export">The export; null: none was made.</param>
    /// <param name="row">The row.</param>
    public static void Fields(ProofLeanExportResult? export, Dictionary<string, object?> row)
    {
        row["export_outcome"] = export?.Outcome.ToString();
        row["export_sha256"] = export?.Sha256 is { Length: > 0 } digest ? digest : null;
        row["export_bytes"] = export?.Bytes;
        row["export_seconds"] = export == null ? null : Math.Round(export.Seconds, 3);
        row["export_reason"] = export?.Reason is { Length: > 0 } reason ? reason : null;
    }

    /// <summary>
    /// The kept messages that hold what none may: an absolute path in any platform's shape, one of
    /// the machine's own folders in any spelling, the user's name. Each named with where it was kept.
    /// </summary>
    /// <param name="messages">The messages, each with where it was kept.</param>
    /// <param name="folders">The machine's folders the run used.</param>
    /// <returns>The messages that hold any, in words.</returns>
    public static List<string> Leaks(IEnumerable<(string Where, string Message)> messages, IEnumerable<string> folders)
    {
        var user = Environment.UserName;
        var known = folders.Concat([Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.GetTempPath()])
            .Where(folder => folder.Trim('/', '\\').Length > 3).Select(Plain).Distinct().ToList();
        var leaks = new List<string>();
        foreach (var (where, message) in messages)
        {
            if (message.Length == 0)
                continue;

            var plain = Plain(message);
            var why = user.Length >= 3 && message.Contains(user, StringComparison.OrdinalIgnoreCase) ? "the user's name"
                : known.FirstOrDefault(folder => plain.Contains(folder, StringComparison.OrdinalIgnoreCase)) is { } folder ? "a folder of the machine"
                : AbsolutePath().Match(message) is { Success: true } path ? "an absolute path (" + path.Value.Trim() + ")"
                : null;
            if (why != null)
                leaks.Add($"{where}: {why}: {message.ReplaceLineEndings(" ")[..Math.Min(200, message.Length)]}");
        }

        return leaks;
    }

    #endregion

    #region Tools

    /// <summary>A text with its separators made one forward slash each: what folders are looked for in.</summary>
    private static string Plain(string text)
    {
        return SEPARATORS().Replace(text, "/").TrimEnd('/');
    }

    [GeneratedRegex(@"[\\/]+")]
    private static partial Regex SEPARATORS();

    /// <summary>A path of two parts after a slash, a drive and a separator, a device prefix, a share, a file address.</summary>
    [GeneratedRegex(@"(?:^|[\s'""`(\[{=,;|])(?:/[^\s/\\'""`<>|(){}\[\],;:]+){2,}|(?<![A-Za-z0-9])[A-Za-z]:[\\/]|\\\\[?.]\\|(?:^|\s)\\\\[A-Za-z0-9]|file://", RegexOptions.IgnoreCase)]
    private static partial Regex AbsolutePath();

    #endregion
}
