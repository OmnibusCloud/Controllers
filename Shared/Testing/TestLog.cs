using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace OutWit.Controller.Testing;

/// <summary>
/// A log the tests hand to the engine. The engine makes one of its own when it is given none, and
/// that one keeps its lines in a list without a lock: two activities of a parallel block that log
/// at the same time break it, and every later use of the engine then fails. A test that runs
/// activities side by side gives the engine this one.
/// </summary>
internal sealed class TestLog : ILogger
{
    #region Fields

    private readonly ConcurrentQueue<string> m_lines = new();

    #endregion

    #region ILogger

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        m_lines.Enqueue($"{logLevel}: {formatter(state, exception)}");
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

    #region Functions

    /// <summary>Forgets the lines so far.</summary>
    public void Clear()
    {
        m_lines.Clear();
    }

    #endregion

    #region Properties

    /// <summary>Every line so far: its level, a colon and the text.</summary>
    public IReadOnlyList<string> Lines => m_lines.ToArray();

    /// <summary>The warnings so far.</summary>
    public IReadOnlyList<string> Warnings => m_lines.Where(line => line.StartsWith(nameof(LogLevel.Warning), StringComparison.Ordinal)).ToArray();

    #endregion
}
