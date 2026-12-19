using System.Collections;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.SettleReplay</c> on the host: a replay's round taken in and settled (<see cref="ProofReplayTake"/>), and the run's ledger stored anew.</summary>
internal sealed class WitActivityAdapterProofSettleReplay : WitActivityAdapterProofHost<WitActivityProofSettleReplay>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofSettleReplay(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofSettleReplay activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var word = ProofAdapterTools.Word(pool, activity.Step, ProofReplayStep.ROUNDS, "Step");
        var (step, again) = ProofReplayStep.Of(word)!.Value;
        var packages = Items(pool, activity.Packages, "Packages");
        var returned = Items(pool, activity.Returned, "Returned");

        var ledger = await ProofReplayLedger.OpenAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), call.Blobs);
        await ProofReplayTake.RunAsync(ledger, step, again, packages, returned, call);
        var round = ledger.Data.Rounds[^1];

        Logger.LogInformation("Proof.SettleReplay: {Round}: {Packages} package(s) sent, {Results} result(s) came back, {Answers} taken, {Bound} of them bound, {Lost} lost; refused: {Rejected}; faults: {Faults}",
            word, round.Packages.Count, returned.Count, round.Answers.Count, round.Answers.Count(answer => answer.Bound), round.Lost,
            Words(round.Rejected), Words(round.Faults));
        Return(activity, pool, await ledger.StoreAsync(call.Folder));
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger, the round's word, its packages and what came back.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofSettleReplay CreateActivity(IWitParameter[] parameters)
    {
        var (word, references) = ProofAdapterTools.Worded(parameters, Logger, 1, "Run", "Step", "Packages", "Returned");
        return new WitActivityProofSettleReplay { Run = references[0], Step = word, Packages = references[2], Returned = references[3] };
    }

    #endregion

    #region Tools

    /// <summary>The items of a collection variable, of whatever kind of the replay's it holds.</summary>
    private static List<object?> Items(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        if (!pool.TryGetObject(reference, out var value) || value is not IEnumerable items)
            throw new InvalidOperationException($"Failed to get parameter '{name}': a collection.");

        return [.. items.Cast<object?>()];
    }

    private static string Words(IReadOnlyCollection<Model.ProofCountData> counts)
    {
        return counts.Count == 0 ? "none" : string.Join(", ", counts.Select(count => $"{count.Count} {count.Name}"));
    }

    #endregion
}
