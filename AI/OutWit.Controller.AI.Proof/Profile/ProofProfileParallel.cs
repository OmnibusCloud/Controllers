using System.Runtime.ExceptionServices;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Work on many files at once, on half of the machine's cores at most: reading and hashing gigabytes
/// is beside what the machine is used for.
/// </summary>
internal static class ProofProfileParallel
{
    #region Constants

    private const int MOST = 8;

    #endregion

    #region Functions

    /// <summary>
    /// Does a piece of work for every number below a count. The first failure ends the work and is
    /// thrown as it is.
    /// </summary>
    /// <param name="count">The count.</param>
    /// <param name="work">The work for one number.</param>
    /// <param name="token">Cancels the work between two pieces.</param>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    public static void For(int count, Action<int> work, CancellationToken token)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, MOST), CancellationToken = token };
        try
        {
            Parallel.For(0, count, options, work);
        }
        catch (AggregateException exception)
        {
            token.ThrowIfCancellationRequested();
            ExceptionDispatchInfo.Throw(exception.InnerExceptions[0]);
        }
    }

    #endregion
}
