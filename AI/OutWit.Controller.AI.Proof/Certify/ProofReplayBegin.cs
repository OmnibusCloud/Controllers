using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// What <c>Proof.Begin</c> does for a <c>replay</c>: the bounded preflight (<see cref="ProofReplayPreflight"/>), which
/// ends the job with its sentences when it refuses the submission; otherwise the run's ledger with what the preflight
/// read, and for the compiled form the blob of the manifest's modules every package of it names.
/// </summary>
internal static class ProofReplayBegin
{
    #region Functions

    /// <summary>
    /// Begins a run.
    /// </summary>
    /// <param name="manifest">The manifest's blob.</param>
    /// <param name="challenge">The challenge's blob.</param>
    /// <param name="project">The project blob.</param>
    /// <param name="options">The options as given.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The ledger's blob.</returns>
    /// <exception cref="InvalidOperationException">The preflight refuses the submission: the words say why.</exception>
    public static async Task<Guid> RunAsync(Guid manifest, Guid challenge, Guid project, ProofReplayOptionsData options, ProofHostCall call)
    {
        var manifestPath = await call.Blobs.GetLocalPathAsync(manifest).ConfigureAwait(false);
        var challengePath = await call.Blobs.GetLocalPathAsync(challenge).ConfigureAwait(false);
        var projectPath = await call.Blobs.GetLocalPathAsync(project).ConfigureAwait(false);
        call.Report(0, "reading the manifest, the challenge and the project blob");

        var preflight = await Task.Run(() => ProofReplayPreflight.Of(manifestPath, challengePath, projectPath, options, call.Cancellation), call.Cancellation).ConfigureAwait(false);
        if (!preflight.Data.Runnable)
            throw new InvalidOperationException(ProofReplayPreflight.Refusal(preflight.Data));

        var inputs = new ProofReplayInputsData
        {
            ManifestBlobId = manifest,
            ManifestSha256 = ProofPackageCodec.HashFile(manifestPath),
            ManifestBytes = new FileInfo(manifestPath).Length,
            ChallengeBlobId = challenge,
            ChallengeBytes = new FileInfo(challengePath).Length,
            ProjectBlobId = project,
            ProjectSha256 = preflight.ProjectSha256,
            ProjectBytes = preflight.ProjectBytes,
            Manifest = preflight.Manifest!,
            Challenge = preflight.Challenge!,
            Options = preflight.Options,
            Meta = preflight.Meta
        };

        if (preflight.Manifest!.Compiled is { } compiled)
            inputs.Modules = await ModulesAsync(compiled.Modules, call).ConfigureAwait(false);

        var ledger = new ProofReplayLedger(new ProofReplayLedgerData { Version = ControllerBuildInfo.VERSION, Inputs = inputs }, call.Blobs);
        var blobId = await ledger.StoreAsync(call.Folder).ConfigureAwait(false);
        call.Report(1, "the replay is planned");
        return blobId;
    }

    #endregion

    #region Tools

    /// <summary>The manifest's modules in the controller's package form, a blob every package of the compiled form names.</summary>
    private static async Task<ProofExportBlobData> ModulesAsync(List<Model.Manifest.ProofReplayManifestModuleData> modules, ProofHostCall call)
    {
        var path = Path.Combine(call.Folder, $"{Guid.NewGuid():N}-proof-modules.bin");
        try
        {
            ProofPackageWriter.Write(path, ProofPackageKind.Modules, modules);
            var sha256 = ProofPackageCodec.HashFile(path);
            var bytes = new FileInfo(path).Length;
            return new ProofExportBlobData
            {
                BlobId = await call.Blobs.UploadFileAsync(path).ConfigureAwait(false),
                BlobSha256 = sha256,
                BlobBytes = bytes,
                Sha256 = sha256,
                Bytes = bytes
            };
        }
        finally
        {
            ProofNodeFolders.RemoveFile(path);
        }
    }

    #endregion
}
