using System.Collections;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// <c>Proof.Forget</c> on the host: empties the collection of result packages it is given, which
/// the call is assigned back to. Nothing is deleted: the blobs stay as the platform keeps them,
/// and the documents were written from the ledger before. It reads nothing and decides nothing.
/// </summary>
internal sealed class WitActivityAdapterProofForget : WitActivityAdapterFunction<WitActivityProofForget>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofForget(IWitProcessingManager processingManager, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
    }

    #endregion

    #region Processing

    /// <summary>Empties the collection.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A finished task.</returns>
    /// <exception cref="InvalidOperationException">The call is not assigned back to the variable it is given, the variable is no collection of result packages, or it did not take the empty collection.</exception>
    protected override Task Process(WitActivityProofForget activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        // The variable it is given is the one it empties: a call assigned to another would leave
        // the results where they were.
        if (!string.Equals(activity.Results?.Reference, activity.ReturnReference, StringComparison.Ordinal))
            throw new InvalidOperationException("Proof.Forget empties the variable it is given: the call is assigned back to that variable.");

        if (!pool.TryGetObject(activity.Results, out var results) || EmptyOf(results) is not { } empty)
            throw new InvalidOperationException("Failed to get parameter 'Results': Proof.Forget empties a collection of what machines returned.");

        // A variable that does not take the value is not told apart by the pool: it is read back.
        if (!pool.TrySetValue(activity.ReturnReference, empty)
            || !pool.TryGetObject(activity.ReturnReference, out var emptied) || emptied is not ICollection { Count: 0 })
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");

        return Task.CompletedTask;
    }

    #endregion

    #region Tools

    /// <summary>An empty list of the kind a collection of returned results holds: a check run's, or a replay step's; null for another collection.</summary>
    private static object? EmptyOf(object? results)
    {
        return results switch
        {
            IEnumerable<ProofResultBatchData?> => Array.Empty<ProofResultBatchData?>(),
            IEnumerable<ProofProfileMadeData?> => Array.Empty<ProofProfileMadeData?>(),
            IEnumerable<ProofChallengeExportData?> => Array.Empty<ProofChallengeExportData?>(),
            IEnumerable<ProofCompiledExportData?> => Array.Empty<ProofCompiledExportData?>(),
            IEnumerable<ProofReplayModulesData?> => Array.Empty<ProofReplayModulesData?>(),
            IEnumerable<ProofVerificationResultData?> => Array.Empty<ProofVerificationResultData?>(),
            _ => null
        };
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the collection to empty.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    /// <exception cref="ArgumentException">The call has another number of parameters, or its parameter is not a variable reference.</exception>
    protected override WitActivityProofForget CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityProofForget { Results = ProofAdapterTools.References(parameters, Logger, "Results")[0] };
    }

    #endregion
}
