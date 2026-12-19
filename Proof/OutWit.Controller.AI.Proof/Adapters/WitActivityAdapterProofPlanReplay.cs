using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.PlanReplay</c> on the host: the packages of a replay's next round (<see cref="ProofReplayPlan"/>), as the collection of the step's packages.</summary>
internal sealed class WitActivityAdapterProofPlanReplay : WitActivityAdapterProofHost<WitActivityProofPlanReplay>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofPlanReplay(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofPlanReplay activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var word = ProofAdapterTools.Word(pool, activity.Step, ProofReplayStep.ROUNDS, "Step");
        var (step, again) = ProofReplayStep.Of(word)!.Value;
        var ledger = await ProofReplayLedger.OpenAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), call.Blobs);
        var machines = step == ProofReplayStep.MODULES && !again ? await ProofPool.ReplayWidthAsync(Services, Logger) : null;
        var (packages, refusal) = ProofReplayPlan.Run(ledger, step, again, machines);
        call.Report(1, step.Stage);

        Logger.LogInformation("Proof.PlanReplay: {Round}: {Packages} package(s){Refusal}", word, packages.Count, refusal.Length > 0 ? $"; nothing sent: {refusal}" : "");
        var set = step switch
        {
            _ when step == ProofReplayStep.PROFILE => ProofAdapterTools.TrySetList(pool, activity.ReturnReference, packages.Cast<ProofProfileRequestData?>()),
            _ when step == ProofReplayStep.CHALLENGE => ProofAdapterTools.TrySetList(pool, activity.ReturnReference, packages.Cast<ProofChallengePackageData?>()),
            _ when step == ProofReplayStep.FULL => ProofAdapterTools.TrySetList(pool, activity.ReturnReference, packages.Cast<ProofVerificationPackageData?>()),
            _ => ProofAdapterTools.TrySetList(pool, activity.ReturnReference, packages.Cast<ProofCompiledPackageData?>())
        };

        if (!set)
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}': the round '{word}' gives packages of another kind than the variable holds.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger and the round's word.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofPlanReplay CreateActivity(IWitParameter[] parameters)
    {
        var (word, references) = ProofAdapterTools.Worded(parameters, Logger, 1, "Run", "Step");
        return new WitActivityProofPlanReplay { Run = references[0], Step = word };
    }

    #endregion
}
