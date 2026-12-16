using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// What a run of the pool did, counted as it goes on the threads of its processes: the pooled
/// processes started and their imports, why each was recycled or replaced, how every item's turn
/// ended and by which path, what the last import that failed said, and what a pooled process held at
/// most of its own. Nothing in it names a machine.
/// </summary>
internal sealed class ProofPoolStats
{
    #region Fields

    private readonly object m_lock = new();
    private readonly List<double> m_imports = [];
    private readonly Dictionary<ProofPoolEnding, int> m_endings = [];
    private readonly Dictionary<ProofPoolRecycle, int> m_recycles = [];
    private long m_privateAfterImportLeast = long.MaxValue;
    private long m_privateAfterImportMost;
    private string m_importFailure = "";

    #endregion

    #region Functions

    /// <summary>A pooled process was started, and its import ended as it says.</summary>
    /// <param name="import">How the import ended.</param>
    public void Started(ProofPoolAttempt import)
    {
        lock (m_lock)
        {
            Processes++;
            if (import.Ending != ProofPoolEnding.Answered)
            {
                ImportsFailed++;
                var said = ProofCheckMessages.Normalise(import.Said, ProofCheckRoots.Machine()).ReplaceLineEndings(" ").Trim();
                m_importFailure = said.Length > 0 ? $"{import.Ending}, {said}" : import.Ending.ToString();
                return;
            }

            m_imports.Add(import.Seconds);
            m_privateAfterImportLeast = Math.Min(m_privateAfterImportLeast, import.Private);
            m_privateAfterImportMost = Math.Max(m_privateAfterImportMost, import.Private);
            PeakPrivate = Math.Max(PeakPrivate, import.Private);
        }
    }

    /// <summary>A pooled process could not be started at all.</summary>
    public void NotStarted()
    {
        lock (m_lock)
        {
            Processes++;
            ImportsFailed++;
        }
    }

    /// <summary>A pooled process was ended between two items, for a reason of the recycling rule.</summary>
    /// <param name="reason">Why.</param>
    public void Recycled(ProofPoolRecycle reason)
    {
        lock (m_lock)
            m_recycles[reason] = m_recycles.GetValueOrDefault(reason) + 1;
    }

    /// <summary>An item has its row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="memory">What the pooled process alone held after the item, in bytes; 0 when it was not asked.</param>
    public void Done(ProofPoolRow row, long memory)
    {
        lock (m_lock)
        {
            m_endings[row.Ending] = m_endings.GetValueOrDefault(row.Ending) + 1;
            if (row.Path == ProofPoolPath.Pool)
                Pooled++;
            else if (row.Ending != ProofPoolEnding.Cancelled)
                Fresh++;

            PeakPrivate = Math.Max(PeakPrivate, memory);
        }
    }

    /// <summary>How many items' turns ended a given way.</summary>
    /// <param name="ending">The way.</param>
    /// <returns>The count.</returns>
    public int Endings(ProofPoolEnding ending)
    {
        lock (m_lock)
            return m_endings.GetValueOrDefault(ending);
    }

    /// <summary>How many pooled processes were recycled for a reason.</summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The count.</returns>
    public int Recycles(ProofPoolRecycle reason)
    {
        lock (m_lock)
            return m_recycles.GetValueOrDefault(reason);
    }

    /// <summary>
    /// The run in words, for a log: the processes, the imports, the recycles, the endings and the
    /// paths, the memory.
    /// </summary>
    /// <returns>The text.</returns>
    public string Describe()
    {
        lock (m_lock)
        {
            var imports = m_imports.Order().ToList();
            var text = new StringBuilder();
            text.Append(CultureInfo.InvariantCulture, $"pooled processes started: {Processes} ({ImportsFailed} could not import)");
            if (imports.Count > 0)
                text.Append(CultureInfo.InvariantCulture, $"; import seconds: median {imports[imports.Count / 2]:F1}, most {imports[^1]:F1}");

            if (m_importFailure.Length > 0)
                text.Append("; the last import that failed: ").Append(m_importFailure);

            text.Append("; recycled: ").Append(Join(m_recycles));
            text.Append(CultureInfo.InvariantCulture, $"; items by path: pool {Pooled}, fresh {Fresh}");
            text.Append("; turns by ending: ").Append(Join(m_endings));
            if (imports.Count > 0)
                text.Append(CultureInfo.InvariantCulture, $"; private memory of a pooled process after its import, MiB: {m_privateAfterImportLeast >> 20}-{m_privateAfterImportMost >> 20}");

            text.Append(CultureInfo.InvariantCulture, $"; at most, MiB: {PeakPrivate >> 20}");
            return text.ToString();
        }
    }

    #endregion

    #region Tools

    private static string Join<T>(Dictionary<T, int> counts) where T : struct, Enum
    {
        return counts.Count == 0 ? "none" : string.Join(", ", counts.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key} {pair.Value}"));
    }

    #endregion

    #region Properties

    /// <summary>How many pooled processes were started (and tried to import).</summary>
    public int Processes { get; private set; }

    /// <summary>How many pooled processes could not be started or could not import.</summary>
    public int ImportsFailed { get; private set; }

    /// <summary>How many items a pooled process gave the result.</summary>
    public int Pooled { get; private set; }

    /// <summary>How many items a fresh process gave the result.</summary>
    public int Fresh { get; private set; }

    /// <summary>The most a pooled process alone held, after its import or after an item, in bytes.</summary>
    public long PeakPrivate { get; private set; }

    /// <summary>The seconds of every import that succeeded, in the order they ended.</summary>
    public IReadOnlyList<double> ImportSeconds
    {
        get
        {
            lock (m_lock)
                return m_imports.ToList();
        }
    }

    #endregion
}
