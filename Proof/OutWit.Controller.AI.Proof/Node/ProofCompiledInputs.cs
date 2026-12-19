using MemoryPack;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a package of the compiled form names, fetched and held to it before anything of it is used: the revision's
/// profile (its document, which must be the one the package names and of the manifest's revision; or the
/// <c>check</c> profile, when the revision is its), the manifest's modules (the files the archive must hold), and
/// the archive itself, of the size and the SHA-256 the manifest states.
/// </summary>
internal sealed class ProofCompiledInputs
{
    #region Functions

    /// <summary>
    /// Fetches and holds a package's inputs.
    /// </summary>
    /// <param name="package">The package, held to the rules.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="retries">The waits between the attempts of a transfer; null: a node's.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The inputs.</returns>
    /// <exception cref="ProofPackageException">An input is not what the package names, or could not be fetched.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofCompiledInputs> FetchAsync(ProofCompiledPackageData package, IWitBlobService blobs, ILogger logger, IReadOnlyList<TimeSpan>? retries, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(blobs);

        var replay = await ProfileAsync(package, blobs, logger, retries, token).ConfigureAwait(false);

        var modulesPath = await ProofPackageTransfer.DownloadAsync(blobs, package.ModulesBlobId, package.ModulesBytes, "the manifest's modules", logger, token, retries).ConfigureAwait(false);
        ProofPackageRules.EnsureFile(modulesPath, package.ModulesBytes, package.ModulesSha256, "the blob of the manifest's modules");
        var modules = ProofPackageReader.Read<ProofReplayManifestModuleData>(modulesPath, ProofPackageKind.Modules, package.ModuleCount, ProofCompiledRules.MAX_MODULE_FRAME_BYTES);
        var files = ProofCompiledFiles.Of(modules, out var problem) ?? throw new ProofPackageException(ProofResultWords.PACKAGE_INVALID, problem ?? "the manifest's modules are refused");
        if (!files.Modules.Contains(package.SolutionModule, StringComparer.Ordinal))
            throw new ProofPackageException(ProofResultWords.PACKAGE_INVALID, "the package's solution module is none of the manifest's modules");

        var archive = await ProofPackageTransfer.DownloadAsync(blobs, package.ArchiveBlobId, package.ArchiveBytes, "the compiled files", logger, token, retries).ConfigureAwait(false);
        ProofPackageRules.EnsureFile(archive, package.ArchiveBytes, package.ArchiveSha256, "the archive of the compiled files");
        return new ProofCompiledInputs { Replay = replay, Modules = modules, Files = files, Archive = archive };
    }

    /// <summary>
    /// Reads a profile's document as it travels.
    /// </summary>
    /// <param name="path">The document's file, held to its record.</param>
    /// <returns>The document.</returns>
    /// <exception cref="ProofPackageException">The file is no document.</exception>
    public static ProofProfileData ReadProfile(string path)
    {
        try
        {
            return MemoryPackSerializer.Deserialize<ProofProfileData>(File.ReadAllBytes(path)) ?? throw new InvalidDataException();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "the profile's document cannot be read");
        }
    }

    #endregion

    #region Tools

    /// <summary>The replay profile the package names, of the manifest's revision; null when the revision is the <c>check</c> profile's.</summary>
    private static async Task<ProofProfileReplay?> ProfileAsync(ProofCompiledPackageData package, IWitBlobService blobs, ILogger logger, IReadOnlyList<TimeSpan>? retries, CancellationToken token)
    {
        if (package.Profile is not { } reference)
        {
            if (package.Lean != ProofProfilePins.LEAN_VERSION || package.LeanGithash != ProofProfilePins.LEAN_GITHASH || package.Mathlib != ProofProfilePins.MATHLIB_COMMIT)
                throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, "the package names no profile, and its revision is not the check profile's");

            return null;
        }

        var path = await ProofPackageTransfer.DownloadAsync(blobs, reference.BlobId, reference.Bytes, "a profile's document", logger, token, retries).ConfigureAwait(false);
        ProofPackageRules.EnsureFile(path, reference.Bytes, reference.Sha256, "the profile's document");
        var profile = ReadProfile(path);
        if (profile.Id != reference.Id || profile.Environment.ManifestSha256 != reference.ManifestSha256 || profile.Mathlib.Commit != package.Mathlib
            || profile.Lean.Version != package.Lean || profile.Lean.Githash != package.LeanGithash)
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the profile's document is not the one the package names, or not of the manifest's revision");

        return ProofProfileReplay.Of(profile, ProofProfilePlatforms.Current, out var problem)
               ?? throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, "the profile's document is refused: " + problem);
    }

    #endregion

    #region Properties

    /// <summary>The revision's replay profile; null when the revision is the <c>check</c> profile's.</summary>
    public required ProofProfileReplay? Replay { get; init; }

    /// <summary>The manifest's modules, in its order.</summary>
    public required IReadOnlyList<ProofReplayManifestModuleData> Modules { get; init; }

    /// <summary>The files the archive must hold.</summary>
    public required ProofCompiledFiles Files { get; init; }

    /// <summary>The archive's file, held to its size and SHA-256.</summary>
    public required string Archive { get; init; }

    #endregion
}
