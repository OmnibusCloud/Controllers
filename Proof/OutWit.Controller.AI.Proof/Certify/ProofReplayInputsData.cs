using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// What a <c>replay</c> was given, as its preflight read it: the three blobs with their sizes and SHA-256s, the
/// manifest, the challenge, the options as the run uses them, the export's first line (export form), and the blob of the
/// manifest's modules every package of the compiled form names.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofReplayInputsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayInputsData other)
            return false;

        return ManifestBlobId.Is(other.ManifestBlobId)
               && ManifestSha256.Is(other.ManifestSha256)
               && ManifestBytes.Is(other.ManifestBytes)
               && ChallengeBlobId.Is(other.ChallengeBlobId)
               && ChallengeBytes.Is(other.ChallengeBytes)
               && ProjectBlobId.Is(other.ProjectBlobId)
               && ProjectSha256.Is(other.ProjectSha256)
               && ProjectBytes.Is(other.ProjectBytes)
               && Manifest.Check(other.Manifest)
               && Challenge.Check(other.Challenge)
               && Options.Check(other.Options)
               && Meta.Check(other.Meta)
               && Modules.Check(other.Modules);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayInputsData Clone()
    {
        return new ProofReplayInputsData
        {
            ManifestBlobId = ManifestBlobId,
            ManifestSha256 = ManifestSha256,
            ManifestBytes = ManifestBytes,
            ChallengeBlobId = ChallengeBlobId,
            ChallengeBytes = ChallengeBytes,
            ProjectBlobId = ProjectBlobId,
            ProjectSha256 = ProjectSha256,
            ProjectBytes = ProjectBytes,
            Manifest = Manifest.Clone(),
            Challenge = Challenge.Clone(),
            Options = Options.Clone(),
            Meta = Meta?.Clone(),
            Modules = Modules?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The manifest's blob.</summary>
    [MemoryPackOrder(0)]
    public Guid ManifestBlobId { get; set; }

    /// <summary>The SHA-256 of the manifest's bytes.</summary>
    [MemoryPackOrder(1)]
    public string ManifestSha256 { get; set; } = "";

    /// <summary>The manifest's size.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public long ManifestBytes { get; set; }

    /// <summary>The challenge's blob; its SHA-256 is the challenge's own (<see cref="ProofChallengeData.Sha256"/>).</summary>
    [MemoryPackOrder(3)]
    public Guid ChallengeBlobId { get; set; }

    /// <summary>The challenge's size.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long ChallengeBytes { get; set; }

    /// <summary>The project blob: the export or the archive of compiled files.</summary>
    [MemoryPackOrder(5)]
    public Guid ProjectBlobId { get; set; }

    /// <summary>The project blob's SHA-256, as read: the manifest's.</summary>
    [MemoryPackOrder(6)]
    public string ProjectSha256 { get; set; } = "";

    /// <summary>The project blob's size, as read: the manifest's.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public long ProjectBytes { get; set; }

    /// <summary>The manifest.</summary>
    [MemoryPackOrder(8)]
    public ProofReplayManifestData Manifest { get; set; } = new();

    /// <summary>The challenge.</summary>
    [MemoryPackOrder(9)]
    public ProofChallengeData Challenge { get; set; } = new();

    /// <summary>The options as the run uses them.</summary>
    [MemoryPackOrder(10)]
    public ProofReplayOptionsData Options { get; set; } = new();

    /// <summary>The export's first line (export form); null in the compiled form.</summary>
    [MemoryPackOrder(11)]
    public ProofExportMetaData? Meta { get; set; }

    /// <summary>The manifest's modules in the controller's package form (compiled form); null in the export form.</summary>
    [MemoryPackOrder(12)]
    public ProofExportBlobData? Modules { get; set; }

    #endregion
}
