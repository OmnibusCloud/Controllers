using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Profile;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// A trusted environment for a Mathlib revision (<c>proof-profile/1</c>): the <c>check</c> profile,
/// pinned in the controller, or a replay profile made on two machines and settled. Its identity is
/// Mathlib's full revision, the toolchain's version and archive digest, and the environment manifest's
/// SHA-256; <see cref="Id"/> is a label for people.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileData other)
            return false;

        return Id.Is(other.Id)
               && Lean.Check(other.Lean)
               && Mathlib.Check(other.Mathlib)
               && Cache.Check(other.Cache)
               && Asset.Check(other.Asset)
               && Environment.Check(other.Environment)
               && MachinesAgreed.Is(other.MachinesAgreed)
               && ReproducedFromSource.Is(other.ReproducedFromSource);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileData Clone()
    {
        return new ProofProfileData
        {
            Id = Id,
            Lean = Lean.Clone(),
            Mathlib = Mathlib.Clone(),
            Cache = Cache.Clone(),
            Asset = Asset?.Clone(),
            Environment = Environment.Clone(),
            MachinesAgreed = MachinesAgreed,
            ReproducedFromSource = ReproducedFromSource
        };
    }

    #endregion

    #region Properties

    /// <summary><c>id</c>: <c>lean-&lt;version&gt;-mathlib-&lt;first 8 of the commit&gt;</c>, a label.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Id { get; set; } = "";

    /// <summary><c>lean</c>: the toolchain.</summary>
    [MemoryPackOrder(1)]
    public ProofProfileLeanData Lean { get; set; } = new();

    /// <summary><c>mathlib</c>: the revision.</summary>
    [MemoryPackOrder(2)]
    public ProofProfileMathlibData Mathlib { get; set; } = new();

    /// <summary><c>cache</c>: the files of Mathlib's cache the environment is made of.</summary>
    [MemoryPackOrder(3)]
    public ProofProfileCacheData Cache { get; set; } = new();

    /// <summary><c>asset</c>: the <c>check</c> profile's release asset; null for a replay profile.</summary>
    [MemoryPackOrder(4)]
    public ProofProfileAssetData? Asset { get; set; }

    /// <summary><c>environment</c>: what Lean reads after unpacking.</summary>
    [MemoryPackOrder(5)]
    public ProofProfileEnvironmentData Environment { get; set; } = new();

    /// <summary><c>machines_agreed</c>: machines whose manifests were equal.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int MachinesAgreed { get; set; }

    /// <summary>
    /// <c>reproduced_from_source</c>: the build server built the revision again from source with the profile's Lean
    /// and found the compared files the same bytes: the <c>.olean</c>, <c>.olean.server</c>, <c>.olean.private</c>,
    /// <c>.ilean</c> and <c>.ir</c> files of every module. The <c>.ir.sig</c> files, which the manifest lists as well,
    /// are not compared.
    /// </summary>
    [ToString]
    [MemoryPackOrder(7)]
    public bool ReproducedFromSource { get; set; }

    #endregion
}
