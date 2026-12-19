using System.Runtime.ExceptionServices;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// Work on the entries of a package, several at once, each place a thread of its own: an entry's work
/// waits for programs for seconds to minutes. The first failure ends every place and is thrown as it is.
/// </summary>
internal static class ProofNodePlaces
{
    #region Functions

    /// <summary>
    /// Does the work of every entry, once.
    /// </summary>
    /// <param name="count">How many there are.</param>
    /// <param name="places">How many are worked on at once.</param>
    /// <param name="work">The work of one, by its place in the package; its token is cancelled with the job and when another entry's work failed.</param>
    /// <param name="token">The job's token: no entry is begun after it is cancelled.</param>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static void Run(int count, int places, Action<int, CancellationToken> work, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(work);

        using var end = CancellationTokenSource.CreateLinkedTokenSource(token);
        var next = -1;
        Exception? failure = null;

        void Place()
        {
            try
            {
                int index;
                while (!end.IsCancellationRequested && (index = Interlocked.Increment(ref next)) < count)
                    work(index, end.Token);
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref failure, exception, null);
                end.Cancel();
            }
        }

        Task.WaitAll([.. Enumerable.Range(0, Math.Clamp(places, 1, Math.Max(1, count)))
            .Select(_ => Task.Factory.StartNew(Place, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))]);

        token.ThrowIfCancellationRequested();
        if (failure != null)
            ExceptionDispatchInfo.Throw(failure);
    }

    #endregion
}
