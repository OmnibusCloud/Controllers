using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Plan</c> on the host: the packages of the run's next fan-out, made of its ledger and its set (<see cref="ProofPlan"/>).</summary>
internal sealed class WitActivityAdapterProofPlan : WitActivityAdapterProofHost<WitActivityProofPlan>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofPlan(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofPlan activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var word = ProofAdapterTools.Word(pool, activity.FanOut, ProofPlan.PLANNED.Select(fanOut => fanOut.Word), "FanOut");
        var packages = await ProofPlan.RunAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), ProofFanOut.Of(word)!, call);

        Logger.LogInformation("Proof.Plan: {FanOut}: {Packages} package(s) with {Entries} entries, {Bytes} bytes", word, packages.Count, packages.Sum(package => package.EntryCount),
            packages.Sum(package => package.EntriesBytes));

        if (!ProofAdapterTools.TrySetList(pool, activity.ReturnReference, packages))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger and the fan-out's word.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofPlan CreateActivity(IWitParameter[] parameters)
    {
        var (word, references) = ProofAdapterTools.Worded(parameters, Logger, 1, "Run", "FanOut");
        return new WitActivityProofPlan { Run = references[0], FanOut = word };
    }

    #endregion
}
