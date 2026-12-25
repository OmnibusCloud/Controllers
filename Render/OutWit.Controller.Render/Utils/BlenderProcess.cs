using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// One Blender executable and the way the controller starts it: headless, its output read in full, the
/// child tied to this process's lifetime, killed with its tree on cancellation, when a wall-clock limit
/// runs out, or, for a run without one, when it has stopped working (<see cref="BlenderStallWatch"/>).
/// Extracted from <see cref="BlenderRunner"/>, which builds the command lines; this class only runs them.
/// </summary>
internal sealed class BlenderProcess
{
    #region Constants

    /// <summary>
    /// The exit code of a run that was ended because Blender had stopped working: never one of Blender's own.
    /// </summary>
    public const int STALLED_EXIT_CODE = -2;

    /// <summary>
    /// How long a process that was killed is waited for: a driver that hangs can keep it from ending.
    /// </summary>
    private static readonly TimeSpan KILL_PATIENCE = TimeSpan.FromSeconds(30);

    #endregion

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
    /// Null for none: a render takes what it takes, and only one that has stopped working is ended, with
    /// <see cref="STALLED_EXIT_CODE"/> and a line of its own in the standard error, as a render that failed.
    /// </param>
    /// <param name="onStdoutLine">
    /// Called with each line of standard output as it arrives (live progress); null to read the output
    /// at the end only. A callback that throws never fails the run.
    /// </param>
    /// <param name="stallWatch">What tells that a run without a limit has stopped working; null for the default.</param>
    /// <returns>The exit code and the whole standard output and error.</returns>
    /// <exception cref="InvalidOperationException">The wall-clock limit ran out.</exception>
    /// <exception cref="OperationCanceledException">The run was cancelled.</exception>
    public async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(
        string args, CancellationToken cancellationToken, TimeSpan? wallClockTimeout = null,
        Action<string>? onStdoutLine = null, BlenderStallWatch? stallWatch = null)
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

        // Both streams are read as they arrive: a long bake prints live progress markers that must reach the
        // caller WHILE the process runs, and the stall watch has to know whether anything came.
        var stdout = new BlenderOutput();
        var stderr = new BlenderOutput();
        var reading = Task.WhenAll(
            stdout.ReadAsync(process.StandardOutput, onStdoutLine, watchdog.Token),
            stderr.ReadAsync(process.StandardError, null, watchdog.Token));

        try
        {
            if (wallClockTimeout != null)
                await process.WaitForExitAsync(watchdog.Token);
            else if (!await WaitForExitOrStallAsync(process, stdout, stderr, stallWatch ?? new BlenderStallWatch(), watchdog.Token))
                return await EndStalledAsync(process, reading, stdout, stderr);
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

        await reading;
        return (process.ExitCode, stdout.ToString(), stderr.ToString());
    }

    #endregion

    #region Tools

    /// <summary>
    /// Waits for the process to end, and looks at it meanwhile.
    /// </summary>
    /// <returns>False when it has stopped working.</returns>
    private static async Task<bool> WaitForExitOrStallAsync(
        Process process, BlenderOutput stdout, BlenderOutput stderr, BlenderStallWatch watch, CancellationToken cancellationToken)
    {
        var exit = process.WaitForExitAsync(cancellationToken);
        while (await Task.WhenAny(exit, Task.Delay(watch.Interval, cancellationToken)) != exit)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Both are asked: a stream that printed is not to be remembered for the next look.
            var printed = stdout.TakePrinted() | stderr.TakePrinted();
            if (watch.Look(printed, ProcessorTime(process)))
                return false;
        }

        await exit;
        return true;
    }

    /// <summary>
    /// Ends a process that has stopped working and gives what it printed until then. One that a hanging driver
    /// keeps from ending is left behind: it is not waited for.
    /// </summary>
    private async Task<(int ExitCode, string Stdout, string Stderr)> EndStalledAsync(
        Process process, Task reading, BlenderOutput stdout, BlenderOutput stderr)
    {
        try { process.Kill(entireProcessTree: true); }
        catch { /* best effort */ }

        try { await reading.WaitAsync(KILL_PATIENCE); }
        catch (Exception exception)
        {
            m_logger.LogWarning("A Blender that had stopped working did not end after it was killed ({Exception})", exception.GetType().Name);
            _ = reading.ContinueWith(task => { _ = task.Exception; }, TaskScheduler.Default);
        }

        return (STALLED_EXIT_CODE, stdout.ToString(), $"{stderr}{Environment.NewLine}Error: Blender printed nothing and used no processor time; it was ended.");
    }

    /// <summary>
    /// The processor time a process has used; null when it cannot be read.
    /// </summary>
    private static TimeSpan? ProcessorTime(Process process)
    {
        try
        {
            process.Refresh();
            return process.TotalProcessorTime;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    #endregion

    #region Properties

    /// <summary>
    /// The Blender executable this runner starts.
    /// </summary>
    public string ExecutablePath => m_executablePath;

    #endregion
}
