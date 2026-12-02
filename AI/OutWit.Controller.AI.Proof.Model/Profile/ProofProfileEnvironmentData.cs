using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Profile;

/// <summary>
/// What Lean reads of a profile after unpacking: how many files and bytes, the SHA-256 of the manifest
/// over a canonical encoding (one line a file: its normalised relative path, its size and its SHA-256,
/// the lines sorted by path), and the digests by kind of compiled file.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileEnvironmentData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileEnvironmentData other)
            return false;

        return Files.Is(other.Files)
               && Bytes.Is(other.Bytes)
               && ManifestSha256.Is(other.ManifestSha256)
               && ByKind.Is(other.ByKind);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileEnvironmentData Clone()
    {
        return new ProofProfileEnvironmentData
        {
            Files = Files,
            Bytes = Bytes,
            ManifestSha256 = ManifestSha256,
            ByKind = [.. ByKind.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>files</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Files { get; set; }

    /// <summary><c>bytes</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long Bytes { get; set; }

    /// <summary><c>manifest_sha256</c>.</summary>
    [MemoryPackOrder(2)]
    public string ManifestSha256 { get; set; } = "";

    /// <summary><c>by_kind</c>.</summary>
    [MemoryPackOrder(3)]
    public List<ProofProfileKindData> ByKind { get; set; } = [];

    #endregion
}
