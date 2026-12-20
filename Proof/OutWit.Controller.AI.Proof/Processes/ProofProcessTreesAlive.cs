using System.Collections.Concurrent;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The process trees that run now, so that none of them outlives the program they were started by. On Windows a tree's
/// Job Object closes with its owner's last handle and ends it. On Linux and macOS a group of processes is nobody's: when
/// the client is quit, the caps that were sampled in it are gone and an item that computes without end would go on until
/// the user logs out. So every tree there is entered here when it starts, and the groups that are left when the process
/// ends by itself (its main function returns, it calls for its end, it is asked to end by a signal) are ended with it. A
/// process that is killed has no such moment: what it leaves is not ended by this.
/// </summary>
internal static class ProofProcessTreesAlive
{
    #region Fields

    private static readonly ConcurrentDictionary<int, Action> TREES = new();
    private static volatile bool m_ending;

    #endregion

    #region Constructors

    static ProofProcessTreesAlive()
    {
        AppDomain.CurrentDomain.ProcessExit += static (_, _) => End();
    }

    #endregion

    #region Functions

    /// <summary>Enters a tree that was started. One that starts while the process ends is ended at once.</summary>
    /// <param name="id">The number of its group: its program's.</param>
    /// <param name="end">Ends every process of it. It must not throw.</param>
    public static void Enter(int id, Action end)
    {
        ArgumentNullException.ThrowIfNull(end);

        TREES[id] = end;
        if (m_ending)
            end();
    }

    /// <summary>Takes a tree out again: its program has ended and been waited for, and its number may be another's soon.</summary>
    /// <param name="id">The number of its group.</param>
    public static void Leave(int id)
    {
        TREES.TryRemove(id, out _);
    }

    #endregion

    #region Tools

    private static void End()
    {
        m_ending = true;
        foreach (var end in TREES.Values)
            end();
    }

    #endregion

    #region Properties

    /// <summary>How many trees run now.</summary>
    public static int Count => TREES.Count;

    #endregion
}
