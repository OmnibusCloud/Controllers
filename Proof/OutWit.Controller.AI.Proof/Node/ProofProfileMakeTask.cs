using System.Diagnostics;
using MemoryPack;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// <c>Proof.MakeProfile</c> on a node: a revision's replay profile made with Mathlib's own tool. The revision's
/// official Lean release, by the SHA-256 GitHub states for it (its archive for every platform is read, so that two
/// machines of other platforms make the same document), is made ready in the store, and on a Windows machine without a
/// git the pinned portable one; its build is held to the
/// manifest's commit; the revision's cache tool fetches the compiled files (<see cref="ProofProfileMathlib"/>); they
/// are unpacked by the release's <c>leantar</c> into the store as the revision's library, what Lean does not read
/// removed. The document lists every packed file by its key, SHA-256 and size, and the environment's manifest by its
/// SHA-256 and kinds: a node that takes the profile later fetches by key and holds every file to it.
/// <para>
/// A machine that cannot do it says so before it fetches anything but the release's description
/// (<see cref="ProofProfileMakeMeans"/>): the folders' depth, the git and the curl first, then, once the description has
/// said how large the release is, the disk of the whole work.
/// </para>
/// </summary>
internal sealed class ProofProfileMakeTask
{
    #region Constants

    /// <summary>The document's file, in the job's folder, as it travels.</summary>
    public const string DOCUMENT = "profile.bin";

    #endregion

    #region Fields

    private readonly ProofNode m_node;
    private readonly IWitBlobService m_blobs;
    private readonly ILogger m_logger;
    private readonly string? m_releases;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the task.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="releases">Where the release is described; null: GitHub's API.</param>
    public ProofProfileMakeTask(ProofNode node, IWitBlobService blobs, ILogger logger, string? releases = null)
    {
        m_node = node;
        m_blobs = blobs;
        m_logger = logger;
        m_releases = releases;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Makes the profile.
    /// </summary>
    /// <param name="request">The revision.</param>
    /// <param name="folder">A folder of the job's own, which the caller removes.</param>
    /// <param name="progress">The share's picture; null: nobody's.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The document made, or why there is none.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public async Task<ProofProfileMadeData> RunAsync(ProofProfileRequestData request, string folder, ProofNodeProgress? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);

        var clock = Stopwatch.StartNew();
        var made = new ProofProfileMadeData { Ticket = ProofTickets.IsWellFormed(request.Ticket) ? request.Ticket : "" };
        try
        {
            ProofProfileMaker.Ensure(request);
            var programs = ProofProfileMakeMeans.Ensure(m_node, folder, m_logger, token);
            List<ProofProfileArchiveData> archives;
            using (var client = ProofProfileReleases.Client())
                archives = await ProofProfileReleases.ArchivesAsync(request.Lean, client, m_releases, token).ConfigureAwait(false);

            var mine = archives.FirstOrDefault(archive => archive.Platform == ProofProfilePlatforms.Current)
                       ?? throw new ProofPackageException(ProofResultWords.TOOLCHAIN_UNAVAILABLE, "the release has no archive for this machine's platform");
            var replay = ProofProfileReplay.Release(request.Lean, request.LeanGithash, request.Mathlib, new ProofProfileArchive { Url = mine.Url, Sha256 = mine.Sha256, Bytes = mine.Bytes });
            using (await m_node.TurnAsync(token).ConfigureAwait(false))
            {
                using var held = await m_node.PrepareMakingAsync(replay, programs.Git == null, folder, progress, m_logger, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (!held.IsReady)
                    throw ProofNodeFaults.Of(held, ProofProfileUse.Make);

                progress?.Prepared();
                made.Steps.AddRange(held.Report.Steps.Select(Step));
                made.FetchedBytes = held.Report.FetchedBytes;
                m_logger.LogInformation("Proof: Mathlib's tool runs {Git}", programs.Git == null ? "the pinned portable git: this machine has none" : "the machine's own git");
                var maker = new ProofProfileMaker(m_node, held.Setup!, new ProofProfilePrograms { Git = programs.Git ?? held.Git, Curl = programs.Curl }, folder, made.Steps);
                var profile = await Task.Factory.StartNew(() => maker.MakeAsync(request, replay, archives, token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                    .Unwrap().ConfigureAwait(false);
                made.Profile = await SendAsync(profile, folder, token).ConfigureAwait(false);
                made.LtarFiles = profile.Cache.Files;
                made.LtarBytes = profile.Cache.Bytes;
                made.EnvironmentFiles = profile.Environment.Files;
                made.EnvironmentBytes = profile.Environment.Bytes;
                made.FetchedBytes += profile.Cache.Bytes;
            }

            progress?.Checked();
        }
        catch (ProofPackageException refused)
        {
            token.ThrowIfCancellationRequested();
            Refused(made, refused.Code, refused.Message);
        }
        catch (ProofProfileException deep) when (deep.Fault == ProofProfileFault.PathTooLong)
        {
            token.ThrowIfCancellationRequested();
            m_logger.LogWarning("Proof: {Reason}", deep.Message);
            Refused(made, ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.DEEP);
        }
        catch (Exception full) when (full is ProofProfileException { Fault: ProofProfileFault.Disk } || (ProofProfileException.IsOfFiles(full) && ProofProfileException.IsDiskFull(full)))
        {
            // The figures, and an error of the system's, which names its file, stay in this machine's log.
            token.ThrowIfCancellationRequested();
            m_logger.LogWarning("Proof: {Reason}", full is ProofProfileException ? full.Message : ProofProfileException.Files("the job's files could not be written", full).Message);
            Refused(made, ProofResultWords.DISK_INSUFFICIENT, ProofNodeFaults.DISK);
        }
        catch (ProofProfileException failure) when (failure.Fault != ProofProfileFault.Cancelled)
        {
            token.ThrowIfCancellationRequested();
            Refused(made, failure.Fault is ProofProfileFault.Fetch or ProofProfileFault.Origin ? ProofResultWords.DOWNLOAD_FAILED : ProofResultWords.PROFILE_UNAVAILABLE, failure.Message);
        }

        made.Seconds = clock.Elapsed.TotalSeconds;
        return made;
    }

    /// <summary>A step of a preparation as the answer lists it.</summary>
    /// <param name="step">The step.</param>
    /// <returns>Its record.</returns>
    public static ProofPreparationStepData Step(ProofProfileStepReport step)
    {
        return new ProofPreparationStepData
        {
            Part = step.Part.ToString().ToLowerInvariant(), Stage = step.Stage.ToString().ToLowerInvariant(), Seconds = step.Seconds, Bytes = step.Bytes, Files = step.Files,
            PeakBytes = step.PeakMemory
        };
    }

    #endregion

    #region Tools

    /// <summary>Writes the document in its travelling form, and sends it.</summary>
    private async Task<ProofProfileRefData> SendAsync(ProofProfileData profile, string folder, CancellationToken token)
    {
        var path = Path.Combine(folder, DOCUMENT);
        await File.WriteAllBytesAsync(path, MemoryPackSerializer.Serialize(profile), token).ConfigureAwait(false);
        var blobId = await ProofPackageTransfer.UploadAsync(m_blobs, path, "a profile's document", m_logger, token, m_node.Retries).ConfigureAwait(false);
        return new ProofProfileRefData
        {
            Id = profile.Id, ManifestSha256 = profile.Environment.ManifestSha256, BlobId = blobId, Sha256 = ProofPackageCodec.HashFile(path), Bytes = new FileInfo(path).Length
        };
    }

    private void Refused(ProofProfileMadeData made, string code, string message)
    {
        m_logger.LogWarning("Proof: this node made no profile: {Code}: {Reason}", code, message);
        made.FaultCode = code;
        made.FaultMessage = ProofCheckMessages.Cut(message);
    }

    #endregion
}
