using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Profile;

/// <summary>
/// One official archive of a Lean release: the platform, its URL, its SHA-256 as the release states it,
/// and its size.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileArchiveData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileArchiveData other)
            return false;

        return Platform.Is(other.Platform)
               && Url.Is(other.Url)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileArchiveData Clone()
    {
        return new ProofProfileArchiveData
        {
            Platform = Platform,
            Url = Url,
            Sha256 = Sha256,
            Bytes = Bytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The platform (<c>linux-x64</c>, <c>osx-arm64</c>, <c>win-x64</c>).</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Platform { get; set; } = "";

    /// <summary><c>url</c>.</summary>
    [MemoryPackOrder(1)]
    public string Url { get; set; } = "";

    /// <summary><c>sha256</c>.</summary>
    [MemoryPackOrder(2)]
    public string Sha256 { get; set; } = "";

    /// <summary><c>bytes</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long Bytes { get; set; }

    #endregion
}
