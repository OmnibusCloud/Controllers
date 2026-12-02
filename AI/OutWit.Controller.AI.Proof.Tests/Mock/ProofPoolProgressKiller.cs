using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What hears a run of the pool in the tests: it keeps the pooled processes that held an item and
/// the items that were done, and ends from outside the process that holds the item sent at a
/// chosen count (a fault the test injects, not one of Lean's), right after the item was written
/// to it.
/// </summary>
internal sealed class ProofPoolProgressKiller : IProofPoolProgress
{
    #region Fields

    private readonly int m_killAt;
    private readonly ConcurrentDictionary<int, bool> m_processes = new();
    private readonly ConcurrentQueue<int> m_done = new();
    private int m_sent;
    private int m_killed;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the listener.
    /// </summary>
    /// <param name="killAt">At which item sent (counted from 1) the process that holds it is ended; 0: never.</param>
    public ProofPoolProgressKiller(int killAt)
    {
        m_killAt = killAt;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public void Sent(int process, int index)
    {
        m_processes[process] = true;
        if (Interlocked.Increment(ref m_sent) != m_killAt)
            return;

        try
        {
            using var held = Process.GetProcessById(process);
            held.Kill();
            Interlocked.Increment(ref m_killed);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            TestContext.Progress.WriteLine($"the process holding item {index} could not be ended: {exception.Message}");
        }
    }

    /// <inheritdoc />
    public void Done(ProofPoolRow row)
    {
        m_done.Enqueue(row.Index);
    }

    #endregion

    #region Properties

    /// <summary>The pooled processes that held an item, by their numbers.</summary>
    public IReadOnlyCollection<int> Processes => m_processes.Keys.ToList();

    /// <summary>The items that were done, in the order they were.</summary>
    public IReadOnlyCollection<int> Finished => m_done.ToList();

    /// <summary>How many processes were ended from outside.</summary>
    public int Killed => m_killed;

    #endregion
}
