using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// One Blender executable and the way the controller starts it: headless, its output read in full, the
/// child tied to this process's lifetime, killed with its tree on cancellation or when a wall-clock limit
/// runs out. Extracted from <see cref="BlenderRunner"/>, which builds the command lines; this class only
/// runs them.
/// </summary>
internal sealed class BlenderProcess
{
    #region Fields

    private readonly string m_executablePath;

    private readonly ILogger m_logger;

    #endregion

    #region Constructors

    /// <summary>
    /// Creates the runner of one Blender executable.
    /// </summary>
    /// <param name="executablePath">The Blender executable.</param>
    /// <param name="logger">The logger the lifetime guard reports to.</param>
    public BlenderProcess(string executablePath, ILogger logger)
    {
        m_executablePath = executablePath;
        m_logger = logger;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs Blender with the given command line and waits for it to end.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="cancellationToken">Cancels the run: the process tree is killed.</param>
    /// <param name="wallClockTimeout">
    /// A limit on the run's duration; when it runs out the process tree is killed and the run fails.
    /// Null for none (renders: cancellation only).
    /// </param>
    /// <param name="onStdoutLine">
    /// Called with each line of standard output as it arrives (live progress); null to read the output
    /// at the end only. A callback that throws never fails the run.
    /// </param>
    /// <returns>The exit code and the whole standard output and error.</returns>
    /// <exception cref="InvalidOperationException">The wall-clock limit ran out.</exception>
    /// <exception cref="OperationCanceledException">The run was cancelled.</exception>
    public async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(
        string args, CancellationToken cancellationToken, TimeSpan? wallClockTimeout = null,
        Action<string>? onStdoutLine = null)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = m_executablePath,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };

        process.Start();
        ProcessTreeGuard.AttachToParentLifetime(process, m_logger);

        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (wallClockTimeout is { } timeout)
            watchdog.CancelAfter(timeout);

        // Streaming per-line reading is opt-in: a long bake prints live progress markers that must reach
        // the caller WHILE the process runs, not after ReadToEnd returns.
        var stdoutTask = onStdoutLine == null
            ? process.StandardOutput.ReadToEndAsync(watchdog.Token)
            : ReadAllLinesStreamingAsync(process.StandardOutput, onStdoutLine, watchdog.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(watchdog.Token);

        try
        {
            await process.WaitForExitAsync(watchdog.Token);
        }
        catch (OperationCanceledException) when (wallClockTimeout != null && watchdog.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); }
            catch { /* best effort */ }
            throw new InvalidOperationException(
                $"Blender process exceeded its {wallClockTimeout.Value.TotalMinutes:0}-minute wall-clock limit and was terminated (args: {args}).");
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch { /* best effort */ }
            throw;
        }

        return (process.ExitCode, await stdoutTask, await stderrTask);
    }

    #endregion

    #region Tools

    /// <summary>
    /// Reads stdout line-by-line, invoking <paramref name="onLine"/> per line AS IT ARRIVES (live
    /// progress), while still accumulating the full text for the caller's post-run parsing. A throwing
    /// callback never fails the run — progress is informational.
    /// </summary>
    private static async Task<string> ReadAllLinesStreamingAsync(
        StreamReader reader, Action<string> onLine, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            builder.AppendLine(line);
            try { onLine(line); }
            catch { /* progress is informational */ }
        }

        return builder.ToString();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The Blender executable this runner starts.
    /// </summary>
    public string ExecutablePath => m_executablePath;

    #endregion
}
