using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// A logger that keeps every line it is given, formatted as a sink would write it (the message, then the
/// exception's text when there is one), so a test can read what a component logged.
/// </summary>
internal sealed class RenderCapturingLogger : ILogger
{
    #region Fields

    private readonly ConcurrentQueue<string> m_lines = new();

    #endregion

    #region ILogger

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var line = formatter(state, exception);
        if (exception != null)
            line += " " + exception;

        m_lines.Enqueue(line);
    }

    #endregion

    #region Properties

    /// <summary>
    /// Every line logged, in order.
    /// </summary>
    public IReadOnlyList<string> Lines => m_lines.ToArray();

    #endregion
}
