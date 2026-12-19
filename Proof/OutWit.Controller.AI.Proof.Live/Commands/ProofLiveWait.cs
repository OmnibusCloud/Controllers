using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Server;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// A script submitted and waited for, with the job's progress, as every command does it: a stop or
/// a status that cannot be read says that the job goes on on the server and what it does there; a
/// job that failed or was cancelled says the server's words.
/// </summary>
internal static class ProofLiveWait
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
    public static async Task<(IProofLiveJob? Job, int Exit)> SubmitAsync(ProofLiveSession session, string script, IReadOnlyList<object?> parameters, string onServer,
        CancellationToken ct)
    {
        var job = await session.Server.SubmitAsync(script, parameters, ct);
        session.Leaks.Allow(job.Id);
        session.Output.WriteLine($"{script} submitted: job {job.Id}");

        var exit = await WaitAsync(session, job, onServer, ct);
        return (exit == ProofLiveExitCodes.OK ? job : null, exit);
    }

    /// <summary>
    /// Waits for a job to end.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    /// <param name="job">The job.</param>
    /// <param name="onServer">What the job does on the server, said when the tool stops waiting for it.</param>
    /// <param name="ct">Stops the waiting; the job goes on on the server.</param>
    /// <returns><see cref="ProofLiveExitCodes.OK"/> when it completed; else the exit code the command ends with.</returns>
    public static async Task<int> WaitAsync(ProofLiveSession session, IProofLiveJob job, string onServer, CancellationToken ct)
    {
        ProofLiveJobEnd end;
        try
        {
            end = await job.WaitAsync(new ProofLiveProgress(session.Output, "progress"), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            session.Output.WriteLine($"{ProofLiveGuard.LOUD}stopped (Ctrl+C) while waiting for the job {job.Id}: it goes on on the server, {onServer}");
            return ProofLiveExitCodes.STOPPED;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            session.Output.WriteLine($"{ProofLiveGuard.LOUD}the job's status could not be read ({exception.GetType().Name}): {exception.Message}");
            session.Output.WriteLine($"{ProofLiveGuard.LOUD}the job {job.Id} goes on on the server, {onServer}");
            return ProofLiveExitCodes.ERROR;
        }

        if (!end.Completed)
        {
            session.Output.WriteLine($"{ProofLiveGuard.LOUD}{end.Status} after {end.Duration:hh\\:mm\\:ss}: {end.Error}");
            return ProofLiveExitCodes.FAILED;
        }

        session.Output.WriteLine($"  completed in {end.Duration:hh\\:mm\\:ss}");
        return ProofLiveExitCodes.OK;
    }

    #endregion
}
