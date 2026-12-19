using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// A processing manager for an activity that is run on its own: nothing is cancelled, and what is
/// reported goes nowhere.
/// </summary>
internal sealed class RenderIdleProcessingManager : IWitProcessingManager
{
    #region IWitProcessingManager

    public void ReportProgress(Guid jobId, IWitActivity activity)
    {
    }

    public void Trace(Guid jobId, string message)
    {
    }

    public void Return(Guid jobId, IReadOnlyList<object?> value)
    {
    }

    public CancellationToken CancellationToken(Guid jobId)
    {
        return System.Threading.CancellationToken.None;
    }

    public void ThrowIfCancellationRequested(Guid jobId)
    {
    }

    public Task WaitAsync(Guid jobId)
    {
        return Task.CompletedTask;
    }

    #endregion
}
