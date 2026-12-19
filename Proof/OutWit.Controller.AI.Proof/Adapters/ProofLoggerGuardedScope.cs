namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// A scope of the host's logger, ended under the rule of <see cref="ProofLoggerGuarded"/>: behind
/// the lock, and an exception of the logger's own goes no further.
/// </summary>
internal sealed class ProofLoggerGuardedScope : IDisposable
{
    #region Fields

    private IDisposable? m_scope;

    #endregion

    #region Constructors

    /// <summary>Wraps a scope the host's logger gave.</summary>
    /// <param name="scope">The scope.</param>
    public ProofLoggerGuardedScope(IDisposable scope)
    {
        m_scope = scope;
    }

    #endregion

    #region IDisposable

    /// <inheritdoc />
    public void Dispose()
    {
        var scope = Interlocked.Exchange(ref m_scope, null);
        if (scope != null)
            ProofLoggerGuarded.End(scope);
    }

    #endregion
}
