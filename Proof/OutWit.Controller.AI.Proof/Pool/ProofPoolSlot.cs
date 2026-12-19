using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// One place of the pool, on a thread of its own: it takes one item at a time from the run's
/// queue and holds at most one Lean process at a time, a pooled one or a fresh one.
/// <para>
/// A pooled process is started for the first item, and again whenever the last one was ended. It
/// is recycled between two items by the recycling rule (<see cref="ProofPoolOptions"/>), or when
/// the next item has another header. When its turn at an item does not end with an answer that
/// gives a result (a crash, the watchdog, the memory cap, an answer that cannot be read or gives
/// no result), the process is ended at once and the item runs again, once, in a fresh process;
/// the next item starts a new pooled process. Since a process takes an item only when it has
/// answered the one before, no item it had not started is lost with it: they are still in the
/// queue. An item that carries its own memory cap runs in a fresh process, and the place's pooled
/// process ends first, since a place holds one share of the machine at a time; so does every item
/// of a place whose pooled processes failed to import as many times in a row as the options
/// allow. A process has imported only when it has shown that it has (<see cref="ProofPoolRepl.Import"/>).
/// A place waits for its share before it starts a process (<see cref="ProofPoolOptions.Admission"/>). A fresh
/// process the machine ended is run once more (<see cref="ProofLeanRetry"/>), as every fresh run of an item is.
/// </para>
/// </summary>
internal sealed class ProofPoolSlot
{
    #region Fields

    private readonly int m_slot;
    private readonly ProofLeanSetup m_setup;
    private readonly IReadOnlyList<ProofLeanItem> m_items;
    private readonly ProofPoolOptions m_options;
    private readonly ConcurrentQueue<int> m_queue;
    private readonly ProofPoolRow?[] m_rows;
    private readonly ProofPoolStats m_stats;
    private ProofPoolRepl? m_repl;
    private int m_generation;
    private int m_failedImports;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a place of the pool.
    /// </summary>
    /// <param name="slot">Its number in the run.</param>
    /// <param name="setup">The toolchain, the search path and the pooled program.</param>
    /// <param name="items">The run's items.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="queue">The places of the items not yet taken.</param>
    /// <param name="rows">The rows, by the items' places; each place writes only those of the items it took.</param>
    /// <param name="stats">The run's counts.</param>
    public ProofPoolSlot(int slot, ProofLeanSetup setup, IReadOnlyList<ProofLeanItem> items, ProofPoolOptions options,
        ConcurrentQueue<int> queue, ProofPoolRow?[] rows, ProofPoolStats stats)
    {
        m_slot = slot;
        m_setup = setup;
        m_items = items;
        m_options = options;
        m_queue = queue;
        m_rows = rows;
        m_stats = stats;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Takes items until the queue is empty or the run is cancelled; an item taken always gets
    /// its row. Once the package begins no import any more (<see cref="ProofLeanImports"/>), a place
    /// without a process takes no item: those left are for the places that have imported. The pooled
    /// process, when there is one, is ended at the end.
    /// </summary>
    /// <param name="token">Cancels the run.</param>
    public void Run(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && (m_repl != null || !IsGivenUp) && m_queue.TryDequeue(out var index))
                Take(index, token);
        }
        finally
        {
            End();
        }
    }

    /// <summary>The result of an item a cancel left without one.</summary>
    public static ProofCheckResult Cancelled()
    {
        return new ProofCheckResult { Verdict = ProofCheckVerdict.Undetermined, Execution = ProofCheckExecution.Cancelled };
    }

    #endregion

    #region Tools

    private void Take(int index, CancellationToken token)
    {
        var item = m_items[index];
        if (item.MemoryCap > 0)
        {
            // The fresh process takes the place's share of the machine: the pooled process, if any, ends first.
            if (m_repl != null)
                Recycle(ProofPoolRecycle.Fresh);

            Fresh(index, ProofPoolEnding.OwnMemoryCap, token);
            return;
        }

        var header = ProofPoolReplProtocol.Header(item);
        if (m_repl != null && m_repl.HasExited())
            Recycle(ProofPoolRecycle.Ended);
        else if (m_repl != null && !string.Equals(m_repl.Header, header, StringComparison.Ordinal))
            Recycle(ProofPoolRecycle.Header);

        if (m_repl == null && !Open(header, token))
        {
            Fresh(index, token.IsCancellationRequested ? ProofPoolEnding.Cancelled : ProofPoolEnding.NotImported, token);
            return;
        }

        var repl = m_repl!;
        var attempt = repl.Ask(item, () => m_options.Progress?.Sent(repl.Id, index), token);
        if (attempt.Ending == ProofPoolEnding.Answered)
        {
            Write(new ProofPoolRow { Index = index, Result = attempt.Result!, Path = ProofPoolPath.Pool, Ending = ProofPoolEnding.Answered }, attempt.Private);
            if (repl.Served >= Math.Max(1, m_options.RecycleItems))
                Recycle(ProofPoolRecycle.Items);
            else if (m_options.RecycleGrowth > 0 && attempt.Private - repl.PrivateAfterImport >= m_options.RecycleGrowth)
                Recycle(ProofPoolRecycle.Growth);

            return;
        }

        // The process's state is not trusted after a turn that did not end with a result.
        End();
        Fresh(index, attempt.Ending, token);
    }

    /// <summary>Starts a pooled process and imports the header; false when none could, and after too many failures in a row every further item runs fresh.</summary>
    private bool Open(string header, CancellationToken token)
    {
        if (m_failedImports >= Math.Max(1, m_options.ImportAttempts) || IsGivenUp || token.IsCancellationRequested)
            return false;

        var folder = Path.Combine(m_options.Folder, $"pool-{m_slot}-{++m_generation}");
        ProofPoolRepl repl;
        try
        {
            repl = ProofPoolRepl.Start(m_setup, folder, m_options.MemoryCap, m_options.Admission, token);
        }
        catch (Exception exception) when (exception is ProofProcessStartException or IOException or UnauthorizedAccessException)
        {
            m_stats.NotStarted();
            m_failedImports++;
            return false;
        }

        var import = repl.Import(header, m_options.ImportCap, token);
        m_stats.Started(import);
        if (import.Ending != ProofPoolEnding.Answered)
        {
            if (import.Ending == ProofPoolEnding.TimedOut)
                m_setup.Imports?.GiveUp();

            repl.Dispose();
            if (import.Ending != ProofPoolEnding.Cancelled)
                m_failedImports++;

            return false;
        }

        m_failedImports = 0;
        m_repl = repl;
        return true;
    }

    /// <summary>Runs an item in a fresh process, under the pool's memory cap when it has none of its own; a cancelled run gives a cancelled row.</summary>
    private void Fresh(int index, ProofPoolEnding why, CancellationToken token)
    {
        var item = m_items[index];
        ProofCheckResult result;
        if (why == ProofPoolEnding.Cancelled || token.IsCancellationRequested)
        {
            result = Cancelled();
            why = ProofPoolEnding.Cancelled;
        }
        else
        {
            var fresh = item.MemoryCap > 0 || m_options.MemoryCap <= 0 ? item : WithCap(item, m_options.MemoryCap);
            try
            {
                result = m_options.Fresh != null
                    ? m_options.Fresh(fresh, token)
                    : ProofLeanRetry.Run(() => ProofLeanRun.Check(m_setup, fresh, token, admission: m_options.Admission), ProofLeanRetry.IsEndedByMachine, m_options.Admission, token);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                result = new ProofCheckResult { Verdict = ProofCheckVerdict.Undetermined, Execution = ProofCheckExecution.Crashed, Cause = ProofCheckCause.NotStarted };
            }
        }

        Write(new ProofPoolRow { Index = index, Result = result, Path = ProofPoolPath.Fresh, Ending = why }, 0);
    }

    private void Write(ProofPoolRow row, long memory)
    {
        m_rows[row.Index] = row;
        m_stats.Done(row, memory);
        m_options.Progress?.Done(row);
    }

    private void Recycle(ProofPoolRecycle reason)
    {
        m_stats.Recycled(reason);
        End();
    }

    private void End()
    {
        m_repl?.Dispose();
        m_repl = null;
    }

    private static ProofLeanItem WithCap(ProofLeanItem item, long memoryCap)
    {
        return new ProofLeanItem
        {
            Folder = item.Folder,
            Assembly = item.Assembly,
            ImportLines = item.ImportLines,
            HardCap = item.HardCap,
            ImportCap = item.ImportCap,
            MemoryCap = memoryCap,
            PermittedAxioms = item.PermittedAxioms,
            AllowNative = item.AllowNative
        };
    }

    #endregion

    #region Properties

    private bool IsGivenUp => m_setup.Imports?.IsGivenUp == true;

    #endregion
}
