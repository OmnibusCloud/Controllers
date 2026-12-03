using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>The processing manager of a host activity that a test runs without an engine: every job shares one cancellation, the test's.</summary>
internal sealed class ProofHostJobs : IWitProcessingManager
{
    #region Fields

    private readonly CancellationTokenSource m_cancellation = new();

    #endregion

    #region Functions

    /// <summary>Cancels every job.</summary>
    public void Cancel()
    {
        m_cancellation.Cancel();
    }

    #endregion

    #region IWitProcessingManager

    /// <inheritdoc />
    public void ReportProgress(Guid jobId, IWitActivity activity)
    {
    }

    /// <inheritdoc />
    public void Trace(Guid jobId, string message)
    {
    }

    /// <inheritdoc />
    public void Return(Guid jobId, IReadOnlyList<object?> value)
    {
    }

    /// <inheritdoc />
    public CancellationToken CancellationToken(Guid jobId)
    {
        return m_cancellation.Token;
    }

    /// <inheritdoc />
    public void ThrowIfCancellationRequested(Guid jobId)
    {
        m_cancellation.Token.ThrowIfCancellationRequested();
    }

    /// <inheritdoc />
    public Task WaitAsync(Guid jobId)
    {
        return Task.CompletedTask;
    }

    #endregion
}
