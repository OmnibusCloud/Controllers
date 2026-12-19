using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A host's logger that keeps every line it is given, in order, with the text of the exception that came
/// with it: what a node's own log holds, for a test that says what must and what must not be in it.
/// </summary>
internal sealed class ProofTestLogger : ILogger
{
    #region ILogger

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Lines.Enqueue((logLevel, formatter(state, exception) + (exception == null ? "" : "\n" + exception.Message + "\n" + exception)));
    }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    #endregion

    #region Properties

    /// <summary>Every line, in the order it was logged.</summary>
    public ConcurrentQueue<(LogLevel Level, string Text)> Lines { get; } = new();

    /// <summary>The whole log.</summary>
    public string Text => string.Join('\n', Lines.Select(line => line.Text));

    #endregion
}
