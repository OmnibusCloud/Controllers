using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// <c>Proof.ChallengeExport</c> of a <c>replay</c> on a node: the package held to its rules; the machine asked whether
/// it can hold a process of the revision's library at all; the revision's profile document fetched and held to the
/// package (or the <c>check</c> profile, when the revision is its); then, in the package's turn, the profile made ready
/// (or found held), the challenge elaborated and exported on it (<see cref="ProofChallengeReplay"/>; on Linux in our
/// sandbox, which the answer names), and the export
/// sent back packed as a blob with its identity. A package the node does not work on comes back with the code and the
/// fixed words of why; a cancelled package gives nothing.
/// </summary>
internal sealed class ProofChallengeTaskReplay
{
    #region Constants

    /// <summary>The wall-clock cap of a copy when its package names none.</summary>
    public static readonly TimeSpan DEFAULT_WALL_CAP = TimeSpan.FromHours(1);

    #endregion

    #region Constructors

    /// <summary>Makes the task.</summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofChallengeTaskReplay(ProofNode node, IWitBlobService blobs, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(blobs);
        ArgumentNullException.ThrowIfNull(logger);

        Node = node;
        Blobs = blobs;
        Logger = logger;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Works on a package.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="folder">A folder of its own, which the caller removes.</param>
    /// <param name="progress">The share's picture; null: nobody's.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The answer, or why the node does not work on the package.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public async Task<ProofChallengeExportData> RunAsync(ProofChallengePackageData package, string folder, ProofNodeProgress? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(package);

        try
        {
            ProofChallengeRules.Ensure(package);
            EnsureMachine();
            var replay = await ProfileAsync(package, token).ConfigureAwait(false);
            using (await Node.TurnAsync(token).ConfigureAwait(false))
            {
                using var profile = await Node.PrepareAsync(replay, progress, Logger, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (!profile.IsReady)
                    throw ProofNodeFaults.Of(profile, ProofProfileUse.Compiled);

                progress?.Prepared();
                var request = new ProofChallengeReplayRequest
                {
                    Modules = package.Modules,
                    Options = package.Options,
                    ThreadStackKb = package.ThreadStackKb,
                    Theorems = package.Theorems,
                    Policy = ProofConfirmPolicy.Of(package.PermittedAxioms, package.AllowNative),
                    Lean = package.Lean,
                    LeanGithash = package.LeanGithash,
                    Folder = Path.Combine(folder, "challenge"),
                    MemoryCap = package.Caps?.MemoryBytes ?? 0,
                    WallCap = package.Caps is { WallSeconds: > 0 } caps ? TimeSpan.FromSeconds(caps.WallSeconds) : DEFAULT_WALL_CAP,

                    // The text is the job owner's: on Linux its programs run in our sandbox, as the compiled form's do.
                    Means = OperatingSystem.IsLinux() ? Node.Means() : null
                };

                // On a thread of its own: it waits for programs.
                var setup = profile.Setup!;
                var result = await Task.Factory.StartNew(() => Node.Lean.ReplayChallenge(setup, request, token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                    .ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                progress?.Checked();
                return await AnswerAsync(package, result, token).ConfigureAwait(false);
            }
        }
        catch (ProofPackageException refused)
        {
            token.ThrowIfCancellationRequested();
            Logger.LogWarning("Proof: this node does not work on a challenge's package: {Code}: {Reason}", refused.Code, refused.Message);
            return new ProofChallengeExportData
            {
                Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "",
                FaultCode = refused.Code,
                FaultMessage = ProofCheckMessages.Cut(refused.Message)
            };
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) && ProofProfileException.Files("", exception).Fault == ProofProfileFault.Disk)
        {
            Logger.LogError(exception, "Proof: the disk is full");
            var disk = ProofNodeFaults.Disk();
            return new ProofChallengeExportData { Ticket = package.Ticket, FaultCode = disk.Code, FaultMessage = disk.Message };
        }
    }

    #endregion

    #region Tools

    /// <summary>The revision's replay profile the package names; null when the revision is the <c>check</c> profile's.</summary>
    private async Task<ProofProfileReplay?> ProfileAsync(ProofChallengePackageData package, CancellationToken token)
    {
        if (package.Profile is not { } reference)
        {
            if (package.Lean != ProofProfilePins.LEAN_VERSION || package.LeanGithash != ProofProfilePins.LEAN_GITHASH || package.Mathlib != ProofProfilePins.MATHLIB_COMMIT)
                throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, "the package names no profile, and its revision is not the check profile's");

            return null;
        }

        var path = await ProofPackageTransfer.DownloadAsync(Blobs, reference.BlobId, reference.Bytes, "a profile's document", Logger, token, Node.Retries).ConfigureAwait(false);
        ProofPackageRules.EnsureFile(path, reference.Bytes, reference.Sha256, "the profile's document");
        var profile = ProofCompiledInputs.ReadProfile(path);
        if (profile.Id != reference.Id || profile.Environment.ManifestSha256 != reference.ManifestSha256 || profile.Mathlib.Commit != package.Mathlib
            || profile.Lean.Version != package.Lean || profile.Lean.Githash != package.LeanGithash)
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the profile's document is not the one the package names, or not of the manifest's revision");

        return ProofProfileReplay.Of(profile, ProofProfilePlatforms.Current, out var problem)
               ?? throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, "the profile's document is refused: " + problem);
    }

    /// <summary>The answer of a challenge that was elaborated: its export packed and sent when there is one.</summary>
    private async Task<ProofChallengeExportData> AnswerAsync(ProofChallengePackageData package, ProofChallengeReplayResult result, CancellationToken token)
    {
        ProofExportBlobData? export = null;
        if (result.Execution == ProofResultWords.COMPLETED && result.Path.Length > 0)
        {
            var clock = Stopwatch.StartNew();
            var packed = result.Path + ".zst";
            var (bytes, sha256) = ProofExportPacking.Pack(result.Path, packed, token);
            ProofNodeFolders.RemoveFile(result.Path);
            var blobId = await ProofPackageTransfer.UploadAsync(Blobs, packed, "a challenge's export", Logger, token, Node.Retries).ConfigureAwait(false);
            ProofNodeFolders.RemoveFile(packed);
            export = new ProofExportBlobData { BlobId = blobId, BlobSha256 = sha256, BlobBytes = bytes, Sha256 = result.Sha256, Bytes = result.Bytes };
            Logger.LogInformation("Proof: a challenge exported: {Bytes} bytes in {Seconds:F1} s, packed in {Packing:F1} s, its programs in the sandbox {Sandbox}", result.Bytes, result.Seconds,
                clock.Elapsed.TotalSeconds, result.Sandbox);
        }
        else
        {
            Logger.LogInformation("Proof: a challenge's export: {Execution} {Refusal}, its programs in the sandbox {Sandbox}", result.Execution, result.Refusal, result.Sandbox);
        }

        return new ProofChallengeExportData
        {
            Ticket = package.Ticket,
            Execution = result.Execution,
            Refusal = result.Refusal,
            Message = ProofCheckMessages.Cut(result.Message),
            Export = export,
            Precheck = result.Precheck,
            Seconds = result.Seconds,
            PeakBytes = result.PeakMemory > 0 ? result.PeakMemory : null,
            Caps = package.Caps?.Clone(),
            Sandbox = result.Sandbox.Length > 0 ? result.Sandbox : ProofResultWords.NONE
        };
    }

    /// <summary>Asks the machine whether it holds a process of the revision's library, before anything is fetched.</summary>
    private void EnsureMachine()
    {
        var answer = Node.Admission.Ask();
        if (answer.Degree > 0 || (answer.Limit != ProofDegreeLimit.Machine && Node.Admission.Held > 0))
            return;

        Logger.LogWarning("Proof: {Reason}", answer.Reason);
        throw ProofNodeFaults.Memory();
    }

    #endregion

    #region Properties

    private ProofNode Node { get; }

    private IWitBlobService Blobs { get; }

    private ILogger Logger { get; }

    #endregion
}
