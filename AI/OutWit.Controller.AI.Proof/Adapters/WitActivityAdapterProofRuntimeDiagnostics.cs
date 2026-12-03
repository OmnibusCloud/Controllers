using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.RuntimeDiagnostics</c>: what the controller of this process carries and can do.</summary>
internal sealed class WitActivityAdapterProofRuntimeDiagnostics : WitActivityAdapterFunction<WitActivityProofRuntimeDiagnostics>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofRuntimeDiagnostics(IWitProcessingManager processingManager, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Reads the diagnostics and sets them as the return value.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A completed task.</returns>
    protected override Task Process(WitActivityProofRuntimeDiagnostics activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var diagnostics = ProofNode.Of(Services, Logger).Diagnostics();
        if (!pool.TrySetValue(activity.ReturnReference, diagnostics))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");

        return Task.CompletedTask;
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: no parameter.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofRuntimeDiagnostics CreateActivity(IWitParameter[] parameters)
    {
        if (parameters.Length != 0)
            throw new ArgumentException($"Expected 0 parameter(s), got {parameters.Length}.");

        return new WitActivityProofRuntimeDiagnostics();
    }

    #endregion

    #region Properties

    private IServiceProvider Services { get; }

    #endregion
}
