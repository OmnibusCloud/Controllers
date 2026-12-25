using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What one node activity of a <c>check</c> run, or of a <c>replay</c>'s fast stage, is given: a
/// reference to a blob that holds the package's entries (its items, its challenges, its confirmations, or
/// the modules it replays, in the controller's package format), never the entries themselves; the profile
/// they run on; and for <c>check</c> the run's options. The message that assigns work to a node stays small however large
/// the set. Every blob the work needs is named here, those its entries name too: the platform keeps and carries the blobs a
/// reference names, and does not look inside one for more.
/// <para>
/// A node refuses the whole package before it reads an entry when it was made for another controller
/// version, names no blob, carries no ticket, or when the blob is not the one named here (its size, its
/// SHA-256) or does not hold exactly the entries named here (their count, their indices), and when an entry needs an
/// export that is not named here.
/// </para>
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofBatchData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofBatchData other)
            return false;

        return Verification.Is(other.Verification)
               && EntriesBlobId.Is(other.EntriesBlobId)
               && EntriesSha256.Is(other.EntriesSha256)
               && EntriesBytes.Is(other.EntriesBytes)
               && EntryCount.Is(other.EntryCount)
               && Ticket.Is(other.Ticket)
               && RequiredControllerVersion.Is(other.RequiredControllerVersion)
               && IndexDigest.Is(other.IndexDigest)
               && ProfileId.Is(other.ProfileId)
               && ProfileManifestSha256.Is(other.ProfileManifestSha256)
               && Options.Check(other.Options)
               && ProjectBlobId.Is(other.ProjectBlobId)
               && ProjectSha256.Is(other.ProjectSha256)
               && ProjectBytes.Is(other.ProjectBytes)
               && ExportBlobIds.Is(other.ExportBlobIds);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofBatchData Clone()
    {
        return new ProofBatchData
        {
            Verification = Verification,
            EntriesBlobId = EntriesBlobId,
            EntriesSha256 = EntriesSha256,
            EntriesBytes = EntriesBytes,
            EntryCount = EntryCount,
            Ticket = Ticket,
            RequiredControllerVersion = RequiredControllerVersion,
            IndexDigest = IndexDigest,
            ProfileId = ProfileId,
            ProfileManifestSha256 = ProfileManifestSha256,
            Options = Options?.Clone(),
            ProjectBlobId = ProjectBlobId,
            ProjectSha256 = ProjectSha256,
            ProjectBytes = ProjectBytes,
            ExportBlobIds = ExportBlobIds == null ? null : [.. ExportBlobIds]
        };
    }

    #endregion

    #region Properties

    /// <summary>What the package asks: <c>check</c>, <c>recheck</c>, <c>challenge_export</c>, <c>confirm</c> or <c>fast</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verification { get; set; } = "";

    /// <summary>The blob with the package's entries.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public Guid EntriesBlobId { get; set; }

    /// <summary>SHA-256 of the entries blob's bytes, lower-case hex; the node checks it before it reads an entry.</summary>
    [MemoryPackOrder(2)]
    public string EntriesSha256 { get; set; } = "";

    /// <summary>Size of the entries blob in bytes.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long EntriesBytes { get; set; }

    /// <summary>Entries in the package: items or modules.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int EntryCount { get; set; }

    /// <summary>
    /// The package's ticket: 16 random bytes as 32 lower-case hex characters. It comes back with the
    /// result, and the host accepts a result only under a ticket it gave out. Never written to a document.
    /// </summary>
    [MemoryPackOrder(5)]
    public string Ticket { get; set; } = "";

    /// <summary>The version of the controller the job runs on; a node on another version refuses the package.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string RequiredControllerVersion { get; set; } = "";

    /// <summary>
    /// SHA-256 over the indices of the package's entries in ascending order (each as four bytes, low byte
    /// first), lower-case hex: what the blob must hold and a result must answer.
    /// </summary>
    [MemoryPackOrder(7)]
    public string IndexDigest { get; set; } = "";

    /// <summary>The profile's id: a label for people.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public string ProfileId { get; set; } = "";

    /// <summary>
    /// The SHA-256 of the profile's environment manifest: with the revision and the toolchain, the
    /// profile's identity.
    /// </summary>
    [MemoryPackOrder(9)]
    public string ProfileManifestSha256 { get; set; } = "";

    /// <summary>
    /// The run's options, resolved by the host (<c>check</c>, <c>recheck</c>); null in a fast-stage
    /// package.
    /// </summary>
    [MemoryPackOrder(10)]
    public ProofCheckOptionsData? Options { get; set; }

    /// <summary>The compiled form's archive (a fast-stage package); empty in a <c>check</c> package.</summary>
    [MemoryPackOrder(11)]
    public Guid ProjectBlobId { get; set; }

    /// <summary>SHA-256 of the archive's bytes; empty in a <c>check</c> package.</summary>
    [MemoryPackOrder(12)]
    public string ProjectSha256 { get; set; } = "";

    /// <summary>Size of the archive in bytes; 0 in a <c>check</c> package.</summary>
    [ToString]
    [MemoryPackOrder(13)]
    public long ProjectBytes { get; set; }

    /// <summary>
    /// The blobs of the exports the entries name (a package of confirmations: each candidate's and its
    /// challenge's), each once; null in a package whose entries name none. The blob of an export that is
    /// not named here goes with its upload's own short term, and is not there for a node that takes its
    /// blobs from another server than the one that stored it.
    /// </summary>
    [MemoryPackOrder(14)]
    public List<Guid>? ExportBlobIds { get; set; }

    #endregion
}
