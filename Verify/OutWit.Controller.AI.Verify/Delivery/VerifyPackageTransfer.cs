using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Verify.Model;
using OutWit.Controller.AI.Verify.Sandbox;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Verify.Delivery;

/// <summary>
/// The node's side of delivery: a task package is downloaded from the blob channel and a
/// result package is uploaded to it. The channel moves a blob in chunks and resumes after a
/// break; on top of that a transfer that fails is tried again here for about five minutes,
/// because one failed item fails the node's whole share. A few downloads run at once, so the
/// packages of a share arrive ahead of the work instead of one before each; the first
/// transfer of all goes alone (<see cref="VerifyBlobGate"/>), and retries are spread so that
/// transfers that failed together do not come back together. Every attempt has a time to
/// finish in, by the size of what it moves (<see cref="TransferTimeout"/>).
/// <para>
/// A node holds what it is sent to the caps itself, whoever made the package: a blob larger
/// than a task package may be, or one that names more tasks than a package may hold, is refused
/// before it is read (<see cref="VerifyBatchRefusedException"/>).
/// </para>
/// <para>
/// The channel's calls take no token, so an attempt that ran out of its time goes on. It is waited
/// for a little longer (<see cref="LATE_TIME"/>) before anything else is tried: what it comes to
/// in that time is the transfer's result, so no second download of the blob starts beside it and
/// no second upload leaves a blob nobody names. A call that is still running after that is left
/// to itself and the next attempt starts; it cannot be stopped, and waiting for it for good would
/// hand the transfer to a dead channel. A download keeps its place among the downloads at once
/// until the calls it left running have ended, for the same time at most, so that a job that is
/// cancelled does not leave its downloads running beside those of the next.
/// </para>
/// </summary>
public static class VerifyPackageTransfer
{
    #region Constants

    /// <summary>Package downloads in flight on this node at once.</summary>
    internal const int FETCH_DEGREE = 4;

    /// <summary>What every attempt of a transfer gets, whatever it moves.</summary>
    public static readonly TimeSpan TRANSFER_BASE_TIME = TimeSpan.FromMinutes(2);

    /// <summary>The slowest a transfer may move its bytes before the attempt counts as failed: 32 KiB a second.</summary>
    public const long TRANSFER_SLOWEST_BYTES_PER_SECOND = 32 * 1024;

    /// <summary>
    /// How long an attempt that ran out of its time is still waited for, and how long a download
    /// keeps its place for the calls it left running. A transfer whose calls end in their time never
    /// meets it.
    /// </summary>
    public static readonly TimeSpan LATE_TIME = TimeSpan.FromSeconds(30);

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

    /// <summary>How far a retry delay is moved at random, as a share of it.</summary>
    private const double SPREAD_SHARE = 0.25;

    private static readonly SemaphoreSlim FETCH = new(FETCH_DEGREE, FETCH_DEGREE);

    private static readonly VerifyBlobGate GATE = new();

    #endregion

    #region Functions

    /// <summary>Downloads a task package into the node's blob cache.</summary>
    /// <param name="blobs">The node's blob service.</param>
    /// <param name="package">The reference.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <returns>The local path of the blob.</returns>
    /// <exception cref="IOException">The download failed at every attempt; the message is fixed words.</exception>
    public static Task<string> FetchAsync(IWitBlobService blobs, VerifyTaskPackageData package, ILogger logger, CancellationToken cancellationToken)
    {
        return FetchAsync(blobs, package, logger, cancellationToken, RETRY_DELAYS);
    }

    /// <summary>Downloads a task package with the times of its attempts as told: for tests of what a failure says and of an attempt that does not end.</summary>
    /// <param name="blobs">The node's blob service.</param>
    /// <param name="package">The reference.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <param name="retryDelays">The waits between the attempts.</param>
    /// <param name="attemptTime">The time one attempt has; null for the time its size gives it (<see cref="TransferTimeout"/>).</param>
    /// <param name="lateTime">The time an attempt that ran out of its own is still waited for; null for <see cref="LATE_TIME"/>.</param>
    /// <returns>The local path of the blob.</returns>
    /// <exception cref="IOException">The download failed at every attempt; the message is fixed words.</exception>
    internal static async Task<string> FetchAsync(IWitBlobService blobs, VerifyTaskPackageData package, ILogger logger, CancellationToken cancellationToken, IReadOnlyList<TimeSpan> retryDelays,
        TimeSpan? attemptTime = null, TimeSpan? lateTime = null)
    {
        var late = lateTime ?? LATE_TIME;
        var left = new List<Task>();

        await FETCH.WaitAsync(cancellationToken);
        try
        {
            return await WithRetryAsync(() => blobs.GetLocalPathAsync(package.TasksBlobId), attemptTime ?? TransferTimeout(package.SizeBytes), late, "download of a task package", logger,
                cancellationToken, retryDelays, left);
        }
        finally
        {
            GiveBack(left, late);
        }
    }

    /// <summary>Reads the task batches of a downloaded package, after checking it is the package the reference names and no larger than a package may be.</summary>
    /// <param name="blobs">The node's blob service, for a package the cache has dropped while it waited for its turn.</param>
    /// <param name="package">The reference.</param>
    /// <param name="path">The local path <see cref="FetchAsync"/> returned.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <returns>The task batches, in order.</returns>
    /// <exception cref="InvalidDataException">The blob is not the package the reference names.</exception>
    /// <exception cref="VerifyBatchRefusedException">The package is larger than a node takes.</exception>
    public static async Task<List<VerifyTaskBatchData>> ReadTasksAsync(IWitBlobService blobs, VerifyTaskPackageData package, string path, ILogger logger, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
            path = await FetchAsync(blobs, package, logger, cancellationToken);

        if (new FileInfo(path).Length > VerifyPackageCodec.MAX_TASKS_IMAGE_BYTES)
            throw new VerifyBatchRefusedException("the task package is larger than a node takes", null);

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        VerifyPackageCodec.EnsureHash(bytes, package.Sha256, "task package");

        var batches = VerifyPackageCodec.ReadTasks(bytes);
        var tasks = batches.Sum(batch => batch.Tasks.Count);
        if (tasks != package.TaskCount)
            throw new InvalidDataException($"The task package holds {tasks} task(s), its reference names {package.TaskCount}.");

        if (tasks > VerifyPackagePlanner.MAX_PACKAGE_TASKS)
            throw new VerifyBatchRefusedException($"the task package holds {tasks} tasks; a node takes no more than {VerifyPackagePlanner.MAX_PACKAGE_TASKS}", null);

        return batches;
    }

    /// <summary>Uploads a result package from the file it was written to.</summary>
    /// <param name="blobs">The node's blob service.</param>
    /// <param name="path">The package file (<see cref="VerifyResultPackageWriter"/>), complete.</param>
    /// <param name="ticket">The ticket of the task package the results answer.</param>
    /// <param name="taskCount">The results in the package.</param>
    /// <param name="batchCount">The batches in the package.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <returns>The reference to return to the host.</returns>
    /// <exception cref="IOException">The upload failed at every attempt; the message is fixed words.</exception>
    public static Task<VerifyResultPackageData> UploadResultsAsync(IWitBlobService blobs, string path, string ticket, int taskCount, int batchCount, ILogger logger, CancellationToken cancellationToken)
    {
        return UploadResultsAsync(blobs, path, ticket, taskCount, batchCount, logger, cancellationToken, RETRY_DELAYS);
    }

    /// <summary>Uploads a result package with the times of its attempts as told: for tests of an attempt that does not end.</summary>
    /// <param name="blobs">The node's blob service.</param>
    /// <param name="path">The package file, complete.</param>
    /// <param name="ticket">The ticket of the task package the results answer.</param>
    /// <param name="taskCount">The results in the package.</param>
    /// <param name="batchCount">The batches in the package.</param>
    /// <param name="logger">Receives a warning per failed attempt.</param>
    /// <param name="cancellationToken">The job's token.</param>
    /// <param name="retryDelays">The waits between the attempts.</param>
    /// <param name="attemptTime">The time one attempt has; null for the time its size gives it (<see cref="TransferTimeout"/>).</param>
    /// <param name="lateTime">The time an attempt that ran out of its own is still waited for; null for <see cref="LATE_TIME"/>.</param>
    /// <returns>The reference to return to the host.</returns>
    /// <exception cref="IOException">The upload failed at every attempt; the message is fixed words.</exception>
    internal static async Task<VerifyResultPackageData> UploadResultsAsync(IWitBlobService blobs, string path, string ticket, int taskCount, int batchCount, ILogger logger,
        CancellationToken cancellationToken, IReadOnlyList<TimeSpan> retryDelays, TimeSpan? attemptTime = null, TimeSpan? lateTime = null)
    {
        var size = new FileInfo(path).Length;
        var sha256 = VerifyPackageCodec.HashFile(path);
        var blobId = await WithRetryAsync(() => blobs.UploadFileAsync(path), attemptTime ?? TransferTimeout(size), lateTime ?? LATE_TIME, "upload of a result package", logger, cancellationToken,
            retryDelays, null);

        return new VerifyResultPackageData
        {
            ResultsBlobId = blobId,
            Sha256 = sha256,
            SizeBytes = size,
            TaskCount = taskCount,
            BatchCount = batchCount,
            Ticket = ticket
        };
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

    private static async Task<T> WithRetryAsync<T>(Func<Task<T>> transfer, TimeSpan timeout, TimeSpan late, string what, ILogger logger, CancellationToken cancellationToken,
        IReadOnlyList<TimeSpan> retryDelays, List<Task>? left)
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
                logger.LogWarning("Verify: the {What} did not end in its time of {Time:F0} s (attempt {Attempt} of {Attempts}); it cannot be stopped, and is waited for up to {Late:F0} s more before anything else is tried",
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
                    logger.LogInformation("Verify: the {What} ended after its time (attempt {Attempt} of {Attempts}); what it came to is taken", what, attempt + 1, retryDelays.Count + 1);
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
                // The last attempt. What the blob channel said stays in the node's log: the
                // error that travels says only what was tried and for how long, since a channel's
                // own words can name a folder or an address of the node.
                logger.LogError(failure, "Verify: the {What} failed {Attempts} time(s) over {Elapsed:F0} s", what, attempt + 1, clock.Elapsed.TotalSeconds);
                throw new IOException($"The {what} failed {attempt + 1} time(s) over {clock.Elapsed.TotalSeconds:F0} s.");
            }

            var delay = Spread(retryDelays[attempt]);
            logger.LogWarning(failure, "Verify: the {What} failed (attempt {Attempt} of {Attempts}); the next one starts in {Delay:F1} s",
                what, attempt + 1, retryDelays.Count + 1, delay.TotalSeconds);

            await Task.Delay(delay, cancellationToken);
        }
    }

    /// <summary>Notes a call that still runs although its attempt is over, for the place of the download it belongs to.</summary>
    private static void Leave(Task? call, List<Task>? left)
    {
        if (call is { IsCompleted: false })
            left?.Add(call);
    }

    /// <summary>
    /// Gives a download's place among the downloads at once back: now when no call of it still
    /// runs, as every download that went well or failed in its time does; otherwise when the
    /// calls it left running have ended, and after the late time at the latest, since a call
    /// that never ends must not hold a place for the life of the process.
    /// </summary>
    private static void GiveBack(List<Task> left, TimeSpan late)
    {
        left.RemoveAll(static call => call.IsCompleted);
        if (left.Count == 0)
        {
            FETCH.Release();
            return;
        }

        // What each call comes to was looked at where it was given up (VerifyBlobGate); here only
        // their end counts.
        var ended = Task.WhenAll(left.Select(static call => call.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)));
        _ = Task.WhenAny(ended, Task.Delay(late)).ContinueWith(static _ => FETCH.Release(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    /// <summary>A delay with a quarter of it taken off or added at random: transfers that failed together do not come back together.</summary>
    private static TimeSpan Spread(TimeSpan delay)
    {
        return delay * (1 - SPREAD_SHARE + 2 * SPREAD_SHARE * Random.Shared.NextDouble());
    }

    #endregion
}
