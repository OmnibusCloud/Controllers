using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Challenge;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The challenge as a certificate prints it: its source and catalogue entry, its modules verbatim with
/// their names and digests, its options and thread stack, the SHA-256 of its document, and the digest
/// and size of its export, which two machines agreed on (null when the challenge export did not
/// complete).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateChallengeData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateChallengeData other)
            return false;

        return Source.Is(other.Source)
               && Catalogue.Check(other.Catalogue)
               && Modules.Is(other.Modules)
               && Options.Is(other.Options)
               && ThreadStackKb.Is(other.ThreadStackKb)
               && Sha256.Is(other.Sha256)
               && ExportSha256.Is(other.ExportSha256)
               && ExportBytes.Is(other.ExportBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateChallengeData Clone()
    {
        return new ProofCertificateChallengeData
        {
            Source = Source,
            Catalogue = Catalogue?.Clone(),
            Modules = [.. Modules.Select(item => item.Clone())],
            Options = [.. Options.Select(item => item.Clone())],
            ThreadStackKb = ThreadStackKb,
            Sha256 = Sha256,
            ExportSha256 = ExportSha256,
            ExportBytes = ExportBytes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>source</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Source { get; set; } = "";

    /// <summary><c>catalogue</c>; null unless the source is a catalogue.</summary>
    [MemoryPackOrder(1)]
    public ProofChallengeCatalogueData? Catalogue { get; set; }

    /// <summary><c>modules</c>, verbatim.</summary>
    [MemoryPackOrder(2)]
    public List<ProofChallengeModuleData> Modules { get; set; } = [];

    /// <summary><c>options</c>.</summary>
    [MemoryPackOrder(3)]
    public List<ProofChallengeOptionData> Options { get; set; } = [];

    /// <summary><c>thread_stack_kb</c>.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long? ThreadStackKb { get; set; }

    /// <summary><c>sha256</c>: of the challenge document's bytes.</summary>
    [MemoryPackOrder(5)]
    public string Sha256 { get; set; } = "";

    /// <summary><c>export_sha256</c>: the challenge's export; null when the challenge export did not complete.</summary>
    [MemoryPackOrder(6)]
    public string? ExportSha256 { get; set; }

    /// <summary><c>export_bytes</c>; null when the challenge export did not complete.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public long? ExportBytes { get; set; }

    #endregion
}
