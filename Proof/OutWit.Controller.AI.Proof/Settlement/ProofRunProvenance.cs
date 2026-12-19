using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What a run ran with: the controller, the pinned profile with the toolchain's archives, the kernel, and the set as
/// it was read. All of it pinned in this version of the controller, which every machine of the run had to have.
/// </summary>
internal static class ProofRunProvenance
{
    #region Functions

    /// <summary>The provenance of a run.</summary>
    /// <param name="set">The set as it was read to its end, or to the row that crossed a limit.</param>
    /// <param name="answered">Whether a machine answered: a run that sent nothing used no sandbox, not even none.</param>
    /// <returns>What the document is written from.</returns>
    public static ProofProvenanceData Of(ProofItemSetSummary set, bool answered)
    {
        return new ProofProvenanceData
        {
            Controller = ControllerBuildInfo.VERSION,
            Model = ProofCapabilities.ModelVersion,
            Kernels = [ProofCapabilities.Kernel],
            Sandboxes = answered ? [ProofResultWords.NONE] : [],
            BytesRead = set.BytesRead,
            BytesReadSha256 = set.BytesReadSha256,
            Rows = set.Rows
        };
    }

    #endregion

    #region Tools

    private static ProofProfileArchiveData Archive(string platform)
    {
        var archive = ProofProfilePins.Toolchain(platform)!.Archive;
        return new ProofProfileArchiveData { Platform = platform, Url = archive.Url, Sha256 = archive.Sha256, Bytes = archive.Bytes };
    }

    #endregion

    #region Properties

    /// <summary>The pinned profile, with the archives of every platform and the manifest of what Lean reads.</summary>
    public static ProofProfileData Profile
    {
        get
        {
            var profile = ProofCapabilities.Profile;
            profile.Lean.Archives = [Archive(ProofProfilePlatforms.WIN_X64), Archive(ProofProfilePlatforms.LINUX_X64), Archive(ProofProfilePlatforms.OSX_ARM64)];
            profile.Environment = new ProofProfileEnvironmentData { Files = ProofProfilePins.Library.Tree.Files, Bytes = ProofProfilePins.Library.Tree.Bytes, ManifestSha256 = ProofProfilePins.MANIFEST_SHA256 };
            profile.ReproducedFromSource = ProofProfilePins.REPRODUCED_FROM_SOURCE;
            return profile;
        }
    }

    #endregion
}
