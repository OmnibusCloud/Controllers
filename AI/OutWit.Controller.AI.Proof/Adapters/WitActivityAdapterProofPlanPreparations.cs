using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// <c>Proof.PlanPreparations</c> on the host: the machines that can take the preparation are counted
/// (<see cref="ProofPool"/>) and an entry is returned for each (<see cref="ProofPlanPreparations"/>).
/// </summary>
internal sealed class WitActivityAdapterProofPlanPreparations : WitActivityAdapterFunction<WitActivityProofPlanPreparations>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="services">The host's services: its nodes manager, when it has one.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofPlanPreparations(IWitProcessingManager processingManager, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Counts the machines and returns an entry for each.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the entries are set.</returns>
    protected override async Task Process(WitActivityProofPlanPreparations activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(activity.Profile, out string? profile))
            throw new InvalidOperationException("Failed to get parameter 'Profile'.");

        var entries = ProofPlanPreparations.Of(profile, await ProofPool.PreparationsAsync(Services, Logger));
        Logger.LogInformation("Proof.PlanPreparations: {Entries} preparation(s) planned, one for each machine that can take one; a plan and no promise", entries.Count);

        if (!ProofAdapterTools.TrySetList(pool, activity.ReturnReference, entries))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: one parameter, the variable that holds the profile's id.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofPlanPreparations CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityProofPlanPreparations { Profile = ProofAdapterTools.References(parameters, Logger, "Profile")[0] };
    }

    #endregion

    #region Properties

    private IServiceProvider Services { get; }

    #endregion
}
