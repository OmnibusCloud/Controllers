using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Take</c> on the host: what a fan-out returned, read once and added to the run's ledger (<see cref="ProofTake"/>).</summary>
internal sealed class WitActivityAdapterProofTake : WitActivityAdapterProofHost<WitActivityProofTake>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofTake(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofTake activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var word = ProofAdapterTools.Word(pool, activity.FanOut, ProofFanOut.ALL.Select(fanOut => fanOut.Word), "FanOut");
        if (!pool.TryGetCollection(activity.Packages, out IReadOnlyList<ProofBatchData?>? packages) || packages == null)
            throw new InvalidOperationException("Failed to get parameter 'Packages'.");

        if (!pool.TryGetCollection(activity.Returned, out IReadOnlyList<ProofResultBatchData?>? returned) || returned == null)
            throw new InvalidOperationException("Failed to get parameter 'Returned'.");

        var (blobId, section) = await ProofTake.RunAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), ProofFanOut.Of(word)!, packages, returned, call);

        Logger.LogInformation("Proof.Take: {FanOut}: {Packages} package(s) with {Entries} entries sent, {Results} result(s) came back, {Bound} of them bound; {Answered} entries have an answer; refused: {Rejected}; faults: {Faults}",
            word, section.Packages, section.Entries, section.Results, section.Bound, section.Answered, Words(section.Rejected), Words(section.Faults));
        Return(activity, pool, blobId);
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger, the fan-out's word, its packages and what came back.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofTake CreateActivity(IWitParameter[] parameters)
    {
        var (word, references) = ProofAdapterTools.Worded(parameters, Logger, 1, "Run", "FanOut", "Packages", "Returned");
        return new WitActivityProofTake { Run = references[0], FanOut = word, Packages = references[2], Returned = references[3] };
    }

    #endregion

    #region Tools

    private static string Words(IReadOnlyCollection<ProofCountData> counts)
    {
        return counts.Count == 0 ? "none" : string.Join(", ", counts.Select(count => $"{count.Count} {count.Name}"));
    }

    #endregion
}
