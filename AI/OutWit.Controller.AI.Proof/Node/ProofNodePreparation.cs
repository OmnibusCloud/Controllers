using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The profile made ready on a node because somebody asks for it ahead of a run. The machine is asked
/// first: one that can never hold a process of the profile is given the toolchain, with which it confirms,
/// and no library it has no use for; one that cannot hold that either is given nothing. One that is merely
/// full now is given everything: a run may come when it is not.
/// </summary>
internal static class ProofNodePreparation
{
    #region Functions

    /// <summary>
    /// Makes the profile ready.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="profile">The profile's id; empty: the controller's own.</param>
    /// <param name="progress">Hears how it goes; null: nobody does.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>What is held now and what it took, or why it is not.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofPreparationData> RunAsync(ProofNode node, string profile, ProofNodeProgress? progress, ILogger logger, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(profile);

        var machine = node.Machine();
        var degree = ProofDegree.Of(machine);
        var prepared = new ProofPreparationData
        {
            ProfileId = ProofProfilePins.ID,
            Prepared = ProofResultWords.NONE,
            CheckDegree = degree.Degree,
            DegreeReason = ProofProfileFacts.Word(degree.Limit, machine)
        };
        if (profile.Length > 0 && !string.Equals(profile, ProofProfilePins.ID, StringComparison.Ordinal))
            return Failed(prepared, ProofResultWords.PROFILE_UNAVAILABLE, "this controller has no profile of that id");

        var use = degree.Limit == ProofDegreeLimit.Machine && degree.Degree == 0 ? ProofProfileUse.Confirm : ProofProfileUse.Check;
        if (use == ProofProfileUse.Confirm && ProofDegree.Small(machine, Confirm.ProofConfirmRequest.LEAST_SHARE) is { Degree: 0, Limit: ProofDegreeLimit.Machine })
            return Failed(prepared, ProofResultWords.MEMORY_INSUFFICIENT, ProofNodeFaults.MEMORY);

        var watch = Stopwatch.StartNew();
        using var answer = await node.PrepareAsync(use, progress, logger, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        progress?.Prepared();
        prepared.Seconds = watch.Elapsed.TotalSeconds;
        prepared.FetchedBytes = answer.Report.FetchedBytes;
        prepared.Steps = [.. answer.Report.Steps.Select(Step)];
        if (!answer.IsReady)
        {
            var fault = ProofNodeFaults.Of(answer, use);
            return Failed(prepared, fault.Code, fault.Message);
        }

        prepared.Prepared = use == ProofProfileUse.Check ? ProofPreparationData.PROFILE : ProofPreparationData.TOOLCHAIN;
        return prepared;
    }

    #endregion

    #region Tools

    private static ProofPreparationData Failed(ProofPreparationData prepared, string code, string message)
    {
        prepared.FaultCode = code;
        prepared.FaultMessage = message;
        return prepared;
    }

    private static ProofPreparationStepData Step(ProofProfileStepReport step)
    {
        return new ProofPreparationStepData
        {
            Part = step.Part.ToString().ToLowerInvariant(),
            Stage = step.Stage.ToString().ToLowerInvariant(),
            Seconds = step.Seconds,
            Bytes = step.Bytes,
            Files = step.Files,
            PeakBytes = step.PeakMemory
        };
    }

    #endregion
}
