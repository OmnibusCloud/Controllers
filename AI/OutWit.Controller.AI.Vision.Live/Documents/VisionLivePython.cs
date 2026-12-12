using System.Diagnostics;
using System.Text.Json;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// The Python step: <c>python/coco_check.py</c> beside the tool, run by the Python the command line names (one with
/// pycocotools), loads every COCO file of a run's folder in pycocotools and round-trips every mask. Its report comes back
/// as files, annotations and failures; a Python that cannot run it is said, and counts as a failure of the step.
/// </summary>
internal static class VisionLivePython
{
    #region Constants

    /// <summary>The script beside the tool.</summary>
    public const string SCRIPT = "python/coco_check.py";

    private static readonly TimeSpan TIMEOUT = TimeSpan.FromMinutes(30);

    #endregion

    #region Functions

    /// <summary>
    /// Runs the step on a folder.
    /// </summary>
    /// <param name="python">The Python to run it with.</param>
    /// <param name="folder">The run's folder.</param>
    /// <returns>The files and annotations it loaded, and its failures (one when the step could not run).</returns>
    public static (long Files, long Annotations, IReadOnlyList<string> Failures) Run(string python, string folder)
    {
        var script = Path.Combine(AppContext.BaseDirectory, SCRIPT.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(script))
            return (0, 0, [$"the step's script {SCRIPT} is not beside the tool"]);

        var report = Path.Combine(Path.GetTempPath(), $"vision-live-coco-{Guid.NewGuid():N}.json");
        try
        {
            var start = new ProcessStartInfo(python) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            foreach (var argument in new[] { "-I", script, "--folder", folder, "--report", report })
                start.ArgumentList.Add(argument);

            using var process = Process.Start(start);
            if (process == null)
                return (0, 0, ["the Python named by --python did not start"]);

            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(TIMEOUT))
            {
                process.Kill(entireProcessTree: true);
                return (0, 0, [$"the Python step did not end within {TIMEOUT.TotalMinutes:0} minutes"]);
            }

            Task.WaitAll(output, error);
            if (Read(report) is not { } read)
                return (0, 0, [$"the Python step wrote no report (exit {process.ExitCode}): {Last(error.Result)}"]);

            var failures = At(read, "failures").ValueKind == JsonValueKind.Array
                ? At(read, "failures").EnumerateArray().Select(failure => $"{Text(failure, "what")}: {Text(failure, "detail")}").ToList()
                : [];
            return (Number(read, "files"), Number(read, "annotations"), failures);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            return (0, 0, [$"the Python named by --python cannot be run ({exception.GetType().Name})"]);
        }
        finally
        {
            try
            {
                File.Delete(report);
            }
            catch (IOException)
            {
                // a report in the temporary folder
            }
        }
    }

    #endregion

    #region Tools

    private static string Last(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? "(nothing on its error stream)" : lines[^1].Length <= 200 ? lines[^1] : lines[^1][..200];
    }

    #endregion
}
