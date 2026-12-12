using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.AI.Vision.Live.KitTests.Mock;

/// <summary>
/// The kit's log: every line the host and the nodes write, kept in order, so that the lines Vision and Render's
/// annotated batch wrote can be held to naming nothing of the machine.
/// </summary>
internal sealed class VisionKitLog : ILogger
{
    #region Fields

    private readonly ConcurrentQueue<string> m_lines = new();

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
        m_lines.Enqueue(formatter(state, exception));
    }

    #endregion

    #region Properties

    /// <summary>Every line so far.</summary>
    public IReadOnlyList<string> Lines => [.. m_lines];

    #endregion
}
