using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Profile;

/// <summary>
/// The files of Mathlib's cache a profile is made of: where they come from, how many and how large, and
/// every file's key and digest (the keys cannot be computed on a node).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileCacheData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileCacheData other)
            return false;

        return Endpoint.Is(other.Endpoint)
               && Container.Is(other.Container)
               && Files.Is(other.Files)
               && Bytes.Is(other.Bytes)
               && Ltar.Is(other.Ltar);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileCacheData Clone()
    {
        return new ProofProfileCacheData
        {
            Endpoint = Endpoint,
            Container = Container,
            Files = Files,
            Bytes = Bytes,
            Ltar = [.. Ltar.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>endpoint</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Endpoint { get; set; } = "";

    /// <summary><c>container</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Container { get; set; } = "";

    /// <summary><c>files</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Files { get; set; }

    /// <summary><c>bytes</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long Bytes { get; set; }

    /// <summary><c>ltar</c>: every file.</summary>
    [MemoryPackOrder(4)]
    public List<ProofProfileLtarData> Ltar { get; set; } = [];

    #endregion
}
