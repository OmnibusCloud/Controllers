using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What one full-stage activity (<c>compare</c> or <c>kernel</c>) is given: which verification, the
/// export's blob and the identity its decompressed bytes must have, the challenge export's blob and
/// digest, what the pre-check expects, the caps the copy runs under, and the axiom policy. Two copies
/// of one package run on two different machines.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofVerificationPackageData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofVerificationPackageData other)
            return false;

        return Verification.Is(other.Verification)
               && Ticket.Is(other.Ticket)
               && RequiredControllerVersion.Is(other.RequiredControllerVersion)
               && ExportBlobId.Is(other.ExportBlobId)
               && ExportBlobSha256.Is(other.ExportBlobSha256)
               && ExportBlobBytes.Is(other.ExportBlobBytes)
               && ExportCompression.Is(other.ExportCompression)
               && ExportSha256.Is(other.ExportSha256)
               && ExportBytes.Is(other.ExportBytes)
               && ChallengeExportBlobId.Is(other.ChallengeExportBlobId)
               && ChallengeExportSha256.Is(other.ChallengeExportSha256)
               && ChallengeExportBytes.Is(other.ChallengeExportBytes)
               && Lean.Is(other.Lean)
               && LeanGithash.Is(other.LeanGithash)
               && Theorems.Is(other.Theorems)
               && Caps.Check(other.Caps)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofVerificationPackageData Clone()
    {
        return new ProofVerificationPackageData
        {
            Verification = Verification,
            Ticket = Ticket,
            RequiredControllerVersion = RequiredControllerVersion,
            ExportBlobId = ExportBlobId,
            ExportBlobSha256 = ExportBlobSha256,
            ExportBlobBytes = ExportBlobBytes,
            ExportCompression = ExportCompression,
            ExportSha256 = ExportSha256,
            ExportBytes = ExportBytes,
            ChallengeExportBlobId = ChallengeExportBlobId,
            ChallengeExportSha256 = ChallengeExportSha256,
            ChallengeExportBytes = ChallengeExportBytes,
            Lean = Lean,
            LeanGithash = LeanGithash,
            Theorems = [.. Theorems],
            Caps = Caps.Clone(),
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative
        };
    }

    #endregion

    #region Properties

    /// <summary><c>compare</c> or <c>kernel</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verification { get; set; } = "";

    /// <summary>The package's ticket. Never written to a document.</summary>
    [MemoryPackOrder(1)]
    public string Ticket { get; set; } = "";

    /// <summary>The version of the controller the job runs on.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string RequiredControllerVersion { get; set; } = "";

    /// <summary>The blob with the export, as uploaded.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public Guid ExportBlobId { get; set; }

    /// <summary>SHA-256 of the blob's bytes.</summary>
    [MemoryPackOrder(4)]
    public string ExportBlobSha256 { get; set; } = "";

    /// <summary>Size of the blob in bytes.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public long ExportBlobBytes { get; set; }

    /// <summary><c>zstd</c> or <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string ExportCompression { get; set; } = "";

    /// <summary>
    /// The SHA-256 the export must have after decompression; another is the refusal
    /// <c>export_digest_mismatch</c>.
    /// </summary>
    [MemoryPackOrder(7)]
    public string ExportSha256 { get; set; } = "";

    /// <summary>
    /// The length the export must have after decompression; another is the refusal
    /// <c>export_size_mismatch</c>.
    /// </summary>
    [ToString]
    [MemoryPackOrder(8)]
    public long ExportBytes { get; set; }

    /// <summary>The blob with the challenge's export.</summary>
    [MemoryPackOrder(9)]
    public Guid ChallengeExportBlobId { get; set; }

    /// <summary>SHA-256 of the challenge's export, as two machines agreed on it.</summary>
    [MemoryPackOrder(10)]
    public string ChallengeExportSha256 { get; set; } = "";

    /// <summary>Size of the challenge's export in bytes.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public long ChallengeExportBytes { get; set; }

    /// <summary>The Lean version the export's meta line must name.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    public string Lean { get; set; } = "";

    /// <summary>The Lean build's commit the meta line must name.</summary>
    [MemoryPackOrder(13)]
    public string LeanGithash { get; set; } = "";

    /// <summary>The main theorems: the pre-check holds the export to them, and the comparator matches them.</summary>
    [MemoryPackOrder(14)]
    public List<string> Theorems { get; set; } = [];

    /// <summary>The caps the copy runs under.</summary>
    [MemoryPackOrder(15)]
    public ProofCapsData Caps { get; set; } = new();

    /// <summary>The axioms an accepted proof may use; empty: none at all.</summary>
    [MemoryPackOrder(16)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary>Whether native-evaluation axioms are permitted.</summary>
    [ToString]
    [MemoryPackOrder(17)]
    public bool AllowNative { get; set; }

    #endregion
}
