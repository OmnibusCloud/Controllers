using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Live.Server;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// A script submitted and waited for, with the job's progress, as every command does it: a stop or
/// a status that cannot be read says that the job goes on on the server and what it does there; a
/// job that failed or was cancelled says the server's words.
/// </summary>
internal static class VisionLiveWait
{
    #region Functions

    /// <summary>
    /// Submits a script and waits for its job to end.
    /// </summary>
    /// <param name="session">The server, the output and the rule, in which the job's id is allowed.</param>
    /// <param name="script">The script.</param>
    /// <param name="parameters">Its parameters in order.</param>
    /// <param name="onServer">What the job does on the server, said when the tool stops waiting for it.</param>
    /// <param name="ct">Stops the waiting; the job goes on on the server.</param>
    /// <returns>The job when it completed; else the exit code the command ends with.</returns>
    public static async Task<(IVisionLiveJob? Job, int Exit)> SubmitAsync(VisionLiveSession session, string script, IReadOnlyList<object?> parameters, string onServer,
        CancellationToken ct)
    {
        var job = await session.Server.SubmitAsync(script, parameters, ct);
        session.Leaks.Allow(job.Id);
        session.Output.WriteLine($"{script} submitted: job {job.Id}");

        var exit = await WaitAsync(session, job, onServer, ct);
        return (exit == VisionLiveExitCodes.OK ? job : null, exit);
    }

    /// <summary>
    /// Waits for a job to end.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    /// <param name="job">The job.</param>
    /// <param name="onServer">What the job does on the server, said when the tool stops waiting for it.</param>
    /// <param name="ct">Stops the waiting; the job goes on on the server.</param>
    /// <returns><see cref="VisionLiveExitCodes.OK"/> when it completed; else the exit code the command ends with.</returns>
    public static async Task<int> WaitAsync(VisionLiveSession session, IVisionLiveJob job, string onServer, CancellationToken ct)
    {
        VisionLiveJobEnd end;
        try
        {
            end = await job.WaitAsync(new VisionLiveProgress(session.Output, "progress"), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            session.Output.WriteLine($"{VisionLiveGuard.LOUD}stopped (Ctrl+C) while waiting for the job {job.Id}: it goes on on the server, {onServer}");
            return VisionLiveExitCodes.STOPPED;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            session.Output.WriteLine($"{VisionLiveGuard.LOUD}the job's status could not be read ({exception.GetType().Name}): {exception.Message}");
            session.Output.WriteLine($"{VisionLiveGuard.LOUD}the job {job.Id} goes on on the server, {onServer}");
            return VisionLiveExitCodes.ERROR;
        }

        if (!end.Completed)
        {
            session.Output.WriteLine($"{VisionLiveGuard.LOUD}{end.Status} after {end.Duration:hh\\:mm\\:ss}: {end.Error}");
            return VisionLiveExitCodes.FAILED;
        }

        session.Output.WriteLine($"  completed in {end.Duration:hh\\:mm\\:ss}");
        return VisionLiveExitCodes.OK;
    }

    #endregion
}
