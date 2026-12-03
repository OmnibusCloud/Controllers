using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// The logger every Proof adapter logs through: the host's logger behind a lock of this
/// controller's, with the logger's own exceptions swallowed. A logging call never decides what
/// becomes of a package.
/// <para>
/// A host gives a controller whatever logger it has; older cloud clients gave an in-memory list
/// without a lock, and a share of several packages logs from several threads at once. The
/// adapter base logs through the logger its constructor was given, so every adapter hands it
/// this one, and the base's own lines are held to the same rule. A line the logger refused is
/// lost and counted (<see cref="Swallowed"/>); nothing else is told.
/// </para>
/// <para>
/// The lock keeps this controller's own lines from each other. It does not make the host's
/// logger safe: the other controllers of the process log into the same logger behind locks of
/// their own, so a line of theirs can still meet a line of Proof's inside it. What makes a call
/// here safe whatever the logger does is that it is caught: a logger that breaks under two
/// writers loses the line, and never the package.
/// </para>
/// <para>
/// An exception is logged without the folders its words name (<see cref="ProofLoggedException"/>).
/// </para>
/// </summary>
internal sealed class ProofLoggerGuarded : ILogger
{
    #region Constants

    // One lock for every Proof adapter of the process: they share the host's one logger, whatever
    // wraps it. The other controllers' lines do not pass through it (see the class's summary).
    private static readonly object GATE = new();

    #endregion

    #region Fields

    private static long m_swallowed;

    private readonly ILogger m_logger;

    #endregion

    #region Constructors

    private ProofLoggerGuarded(ILogger logger)
    {
        m_logger = logger;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Puts a host's logger behind the lock. A logger that is already behind it is returned as it
    /// is; a host without a logger gets one that keeps nothing.
    /// </summary>
    /// <param name="logger">The host's logger, or null.</param>
    /// <returns>The logger an adapter logs through.</returns>
    public static ILogger Wrap(ILogger? logger)
    {
        return logger as ProofLoggerGuarded ?? new ProofLoggerGuarded(logger ?? NullLogger.Instance);
    }

    /// <summary>Ends a scope of the host's logger under the same rule as a line.</summary>
    /// <param name="scope">The scope the host's logger gave.</param>
    internal static void End(IDisposable scope)
    {
        lock (GATE)
        {
            try
            {
                scope.Dispose();
            }
            catch (Exception)
            {
                Interlocked.Increment(ref m_swallowed);
            }
        }
    }

    #endregion

    #region ILogger

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (GATE)
        {
            try
            {
                m_logger.Log(logLevel, eventId, state, exception == null ? null : ProofLoggedException.Of(exception), formatter);
            }
            catch (Exception)
            {
                // The line is lost; the work it was about is not.
                Interlocked.Increment(ref m_swallowed);
            }
        }
    }

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel)
    {
        lock (GATE)
        {
            try
            {
                return m_logger.IsEnabled(logLevel);
            }
            catch (Exception)
            {
                Interlocked.Increment(ref m_swallowed);
                return false;
            }
        }
    }

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        lock (GATE)
        {
            try
            {
                var scope = m_logger.BeginScope(state);
                return scope == null ? null : new ProofLoggerGuardedScope(scope);
            }
            catch (Exception)
            {
                Interlocked.Increment(ref m_swallowed);
                return null;
            }
        }
    }

    #endregion

    #region Properties

    /// <summary>How many times the host's logger threw since the process started; the exceptions went no further.</summary>
    public static long Swallowed => Interlocked.Read(ref m_swallowed);

    #endregion
}
