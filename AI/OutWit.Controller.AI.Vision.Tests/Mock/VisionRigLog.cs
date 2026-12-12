using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The rig host's log, the logger the engine hands its adapters: the named values of every entry written to it, kept
/// until the next run clears them. The activities' own numbers are read from it: what each reading of the fan-outs
/// read of the answers' blobs (<see cref="Reads"/>).
/// </summary>
internal sealed class VisionRigLog : ILogger
{
    #region Fields

    private readonly ConcurrentQueue<IReadOnlyDictionary<string, object?>> m_entries = new();

    private readonly ConcurrentQueue<string> m_problems = new();

    #endregion

    #region Functions

    /// <summary>Forgets every entry.</summary>
    public void Clear()
    {
        m_entries.Clear();
        m_problems.Clear();
    }

    /// <summary>The warnings and errors logged since the last run started, with their exceptions' messages: what a failed job's assertion shows.</summary>
    /// <returns>The messages, in the order they were logged.</returns>
    public List<string> Problems()
    {
        return [.. m_problems];
    }

    /// <summary>What every activity that read the fan-outs logged that it read, in the order it logged it.</summary>
    /// <returns>One entry an activity's reading.</returns>
    public List<VisionRigReads> Reads()
    {
        return
        [
            .. m_entries.Where(values => values.ContainsKey("ArchiveBytesRead") && values.ContainsKey("Activity"))
                .Select(values => new VisionRigReads((string)values["Activity"]!, Number(values, "Archives"), Number(values, "ArchiveBytes"),
                    Number(values, "ArchiveBytesRead"), Number(values, "AnnotationsRead"), Number(values, "AnnotationBytesRead")))
        ];
    }

    #endregion

    #region Tools

    private static long Number(IReadOnlyDictionary<string, object?> values, string name)
    {
        return Convert.ToInt64(values[name], System.Globalization.CultureInfo.InvariantCulture);
    }

    #endregion

    #region ILogger

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var values = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
        {
            foreach (var (name, value) in pairs)
                values[name] = value;
        }

        m_entries.Enqueue(values);
        if (logLevel >= LogLevel.Warning)
            m_problems.Enqueue($"{logLevel}: {formatter(state, exception)}{(exception == null ? "" : $" ({exception.GetType().Name}: {exception.Message})")}");
    }

    #endregion
}
