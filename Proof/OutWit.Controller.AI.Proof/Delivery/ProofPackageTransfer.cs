using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// The node's side of delivery: the blobs of a package are downloaded from the blob channel (its
/// entries, the exports a confirmation reads) and what it made is uploaded to it (rows, exports). The
/// channel moves a blob in chunks and resumes after a break; on top of that a transfer that fails is
/// tried again here for about five minutes. A few downloads and a few uploads run at once; the first transfer of all goes
/// alone (<see cref="ProofBlobGate"/>), and retries are spread so that transfers that failed together
/// do not come back together. Every attempt has a time to finish in, by the size of what it moves
/// (<see cref="TransferTimeout"/>).
/// <para>
/// The channel's calls take no token, so an attempt that ran out of its time goes on. It is waited
/// for a little longer (<see cref="LATE_TIME"/>) before anything else is tried: what it comes to
/// in that time is the transfer's result, so no second download of the blob starts beside it and
/// no second upload leaves a blob nobody names. A call that is still running after that is left
/// to itself and the next attempt starts; it cannot be stopped, and waiting for it for good would
/// hand the transfer to a dead channel. A transfer keeps its place among those of its direction at once
/// until the calls it left running have ended, for the same time at most, so that a job that is
/// cancelled does not leave its transfers running beside those of the next.
/// </para>
/// </summary>
internal static class ProofPackageTransfer
{
    #region Constants

    /// <summary>What every attempt of a transfer gets, whatever it moves.</summary>
    public static readonly TimeSpan TRANSFER_BASE_TIME = TimeSpan.FromMinutes(2);

    /// <summary>The slowest a transfer may move its bytes before the attempt counts as failed: 32 KiB a second.</summary>
    public const long TRANSFER_SLOWEST_BYTES_PER_SECOND = 32 * 1024;

    /// <summary>
    /// How long an attempt that ran out of its time is still waited for, and how long a transfer
    /// keeps its place for the calls it left running. A transfer whose calls end in their time never
    /// meets it.
    /// </summary>
    public static readonly TimeSpan LATE_TIME = TimeSpan.FromSeconds(30);

    /// <summary>Package downloads in flight on this node at once.</summary>
    public const int FETCH_DEGREE = 4;

    /// <summary>Uploads in flight on this node at once: a machine of many processes ends that many exports together, and its line is one.</summary>
    public const int SEND_DEGREE = 4;

    /// <summary>How far a retry delay is moved at random, as a share of it.</summary>
    private const double SPREAD_SHARE = 0.25;

    private static readonly TimeSpan[] RETRY_DELAYS =
    [
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(20),
        TimeSpan.FromSeconds(40),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(60)
    ];

    private static readonly SemaphoreSlim FETCH = new(FETCH_DEGREE, FETCH_DEGREE);

    private static readonly SemaphoreSlim SEND = new(SEND_DEGREE, SEND_DEGREE);

    private static readonly ProofBlobGate GATE = new();

    #endregion

    #region Functions

    /// <summary>Downloads a blob into the node's blob cache.</summary>
    /// <param name="blobs">The node's blob service.</param>
    /// <param name="blobId">The blob.</param>
    /// <param name="bytes">Its size, as its record states it: what its time is reckoned from.</param>
    /// <param name="what">What it is, for the log and for a failure's words.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <param name="retryDelays">The waits between the attempts; null: a node's.</param>
    /// <param name="attemptTime">The time one attempt has; null: the time its size gives it.</param>
    /// <param name="lateTime">The time an attempt that ran out of its own is still waited for; null: <see cref="LATE_TIME"/>.</param>
    /// <returns>The local path of the blob.</returns>
    /// <exception cref="ProofPackageException">The download failed at every attempt (<see cref="ProofResultWords.DOWNLOAD_FAILED"/>).</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<string> DownloadAsync(IWitBlobService blobs, Guid blobId, long bytes, string what, ILogger logger, CancellationToken cancellationToken,
        IReadOnlyList<TimeSpan>? retryDelays = null, TimeSpan? attemptTime = null, TimeSpan? lateTime = null)
    {
        var late = lateTime ?? LATE_TIME;
        var left = new List<Task>();

        await FETCH.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await WithRetryAsync(() => blobs.GetLocalPathAsync(blobId), attemptTime ?? TransferTimeout(bytes), late, "download of " + what,
                ProofResultWords.DOWNLOAD_FAILED, logger, cancellationToken, retryDelays ?? RETRY_DELAYS, left).ConfigureAwait(false);
        }
        finally
        {
            GiveBack(FETCH, left, late);
        }
    }

    /// <summary>Uploads a file as a blob.</summary>
    /// <param name="blobs">The node's blob service.</param>
    /// <param name="path">The file, complete.</param>
    /// <param name="what">What it is, for the log and for a failure's words.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <param name="retryDelays">The waits between the attempts; null: a node's.</param>
    /// <param name="attemptTime">The time one attempt has; null: the time its size gives it.</param>
    /// <param name="lateTime">The time an attempt that ran out of its own is still waited for; null: <see cref="LATE_TIME"/>.</param>
    /// <returns>The blob.</returns>
    /// <exception cref="ProofPackageException">The upload failed at every attempt (<see cref="ProofResultWords.UPLOAD_FAILED"/>).</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<Guid> UploadAsync(IWitBlobService blobs, string path, string what, ILogger logger, CancellationToken cancellationToken,
        IReadOnlyList<TimeSpan>? retryDelays = null, TimeSpan? attemptTime = null, TimeSpan? lateTime = null)
    {
        var late = lateTime ?? LATE_TIME;
        var left = new List<Task>();

        await SEND.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await WithRetryAsync(() => blobs.UploadFileAsync(path), attemptTime ?? TransferTimeout(new FileInfo(path).Length), late, "upload of " + what,
                ProofResultWords.UPLOAD_FAILED, logger, cancellationToken, retryDelays ?? RETRY_DELAYS, left).ConfigureAwait(false);
        }
        finally
        {
            GiveBack(SEND, left, late);
        }
    }

    /// <summary>
    /// The time one attempt of a transfer has: two minutes, and the time its bytes take at the
    /// slowest rate a transfer may have.
    /// </summary>
    /// <param name="bytes">The bytes the transfer moves.</param>
    /// <returns>The time.</returns>
    public static TimeSpan TransferTimeout(long bytes)
    {
        return TRANSFER_BASE_TIME + TimeSpan.FromSeconds(Math.Max(0, bytes) / (double)TRANSFER_SLOWEST_BYTES_PER_SECOND);
    }

    private static async Task<T> WithRetryAsync<T>(Func<Task<T>> transfer, TimeSpan timeout, TimeSpan late, string what, string fault, ILogger logger, CancellationToken cancellationToken,
        IReadOnlyList<TimeSpan> retryDelays, List<Task> left)
    {
        var clock = Stopwatch.StartNew();

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Task<T>? call = null;
            Exception failure;
            try
            {
                return await GATE.RunAsync(() => call = transfer(), timeout, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Leave(call, left);
                throw;
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            if (call is { IsCompleted: false })
            {
                // The attempt ran out of its time and its call goes on. Another attempt beside
                // it would be a second download of the same blob or a second upload of the same
                // rows, so the call is waited for a little longer first.
                logger.LogWarning("Proof: the {What} did not end in its time of {Time:F0} s (attempt {Attempt} of {Attempts}); it cannot be stopped, and is waited for up to {Late:F0} s more before anything else is tried",
                    what, timeout.TotalSeconds, attempt + 1, retryDelays.Count + 1, late.TotalSeconds);

                await ((Task)call).WaitAsync(late, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                if (cancellationToken.IsCancellationRequested)
                {
                    Leave(call, left);
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            if (call is { IsCompleted: true })
            {
                // What the call came to is what the attempt came to, in its time or after it.
                try
                {
                    var result = await call;
                    logger.LogInformation("Proof: the {What} ended after its time (attempt {Attempt} of {Attempts}); what it came to is taken", what, attempt + 1, retryDelays.Count + 1);
                    return result;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    failure = exception;
                }
            }
            else
                Leave(call, left);

            if (attempt >= retryDelays.Count)
            {
                // The last attempt. What the blob channel said stays in the node's log: the words
                // that travel say only what was tried and for how long, since a channel's own
                // words can name a folder or an address of the node.
                logger.LogError(failure, "Proof: the {What} failed {Attempts} time(s) over {Elapsed:F0} s", what, attempt + 1, clock.Elapsed.TotalSeconds);
                throw new ProofPackageException(fault, $"the {what} failed {attempt + 1} time(s) over {clock.Elapsed.TotalSeconds:F0} s");
            }

            var delay = Spread(retryDelays[attempt]);
            logger.LogWarning(failure, "Proof: the {What} failed (attempt {Attempt} of {Attempts}); the next one starts in {Delay:F1} s",
                what, attempt + 1, retryDelays.Count + 1, delay.TotalSeconds);

            await Task.Delay(delay, cancellationToken);
        }
    }

    /// <summary>Notes a call that still runs although its attempt is over, for the place of the transfer it belongs to.</summary>
    private static void Leave(Task? call, List<Task> left)
    {
        if (call is { IsCompleted: false })
            left.Add(call);
    }

    /// <summary>
    /// Gives a transfer's place among those of its direction back: now when no call of it still
    /// runs, as every transfer that went well or failed in its time does; otherwise when the
    /// calls it left running have ended, and after the late time at the latest, since a call
    /// that never ends must not hold a place for the life of the process.
    /// </summary>
    private static void GiveBack(SemaphoreSlim places, List<Task> left, TimeSpan late)
    {
        left.RemoveAll(static call => call.IsCompleted);
        if (left.Count == 0)
        {
            places.Release();
            return;
        }

        // What each call comes to was looked at where it was given up (ProofBlobGate); here only
        // their end counts.
        var ended = Task.WhenAll(left.Select(static call => call.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)));
        _ = Task.WhenAny(ended, Task.Delay(late)).ContinueWith(_ => places.Release(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    /// <summary>A delay with a quarter of it taken off or added at random: transfers that failed together do not come back together.</summary>
    private static TimeSpan Spread(TimeSpan delay)
    {
        return delay * (1 - SPREAD_SHARE + 2 * SPREAD_SHARE * Random.Shared.NextDouble());
    }

    #endregion
}
