using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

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

    /// <summary>
    /// Makes a replay profile ready, as its document names it: the revision's release and its compiled files of
    /// Mathlib, and the pinned toolchain with the program of the statement check, which a project's compiled files of the
    /// revision are exported and replayed with.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="reference">The profile's document, as it travels.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="progress">The share's picture; null: nobody's.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="token">Cancels the preparation.</param>
    /// <returns>What the node holds now, and what it took; it never throws but for a cancel.</returns>
    /// <exception cref="OperationCanceledException">The preparation was cancelled.</exception>
    public static async Task<ProofPreparationData> RunAsync(ProofNode node, ProofProfileRefData reference, IWitBlobService blobs, ProofNodeProgress? progress, ILogger logger,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(reference);

        var machine = node.Machine();
        var degree = ProofDegree.Of(machine);
        var prepared = new ProofPreparationData
        {
            ProfileId = reference.Id, Prepared = ProofResultWords.NONE, CheckDegree = degree.Degree, DegreeReason = ProofProfileFacts.Word(degree.Limit, machine)
        };

        ProofProfileReplay replay;
        try
        {
            var path = await ProofPackageTransfer.DownloadAsync(blobs, reference.BlobId, reference.Bytes, "a profile's document", logger, token, node.Retries).ConfigureAwait(false);
            ProofPackageRules.EnsureFile(path, reference.Bytes, reference.Sha256, "the profile's document");
            var profile = ProofCompiledInputs.ReadProfile(path);
            replay = profile.Id == reference.Id && profile.Environment.ManifestSha256 == reference.ManifestSha256
                ? ProofProfileReplay.Of(profile, ProofProfilePlatforms.Current, out var problem) ?? throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, "the profile's document is refused: " + problem)
                : throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the profile's document is not the one named");
        }
        catch (ProofPackageException refused)
        {
            token.ThrowIfCancellationRequested();
            return Failed(prepared, refused.Code, refused.Message);
        }

        var watch = Stopwatch.StartNew();
        using var answer = await node.PrepareAsync(replay, progress, logger, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        progress?.Prepared();
        prepared.Seconds = watch.Elapsed.TotalSeconds;
        prepared.FetchedBytes = answer.Report.FetchedBytes;
        prepared.Steps = [.. answer.Report.Steps.Select(Step)];
        if (!answer.IsReady)
        {
            var fault = ProofNodeFaults.Of(answer, ProofProfileUse.Compiled);
            return Failed(prepared, fault.Code, fault.Message);
        }

        prepared.Prepared = ProofPreparationData.PROFILE;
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

    /// <summary>A step of a preparation as the record carries it.</summary>
    /// <param name="step">The step.</param>
    /// <returns>The record's step.</returns>
    internal static ProofPreparationStepData Step(ProofProfileStepReport step)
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
