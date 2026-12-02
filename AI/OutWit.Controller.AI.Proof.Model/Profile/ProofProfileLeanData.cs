using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Profile;

/// <summary>
/// A profile's toolchain: the Lean version, its build's commit, and the official release's archives by
/// platform.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofProfileLeanData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileLeanData other)
            return false;

        return Version.Is(other.Version)
               && Githash.Is(other.Githash)
               && Archives.Is(other.Archives);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileLeanData Clone()
    {
        return new ProofProfileLeanData
        {
            Version = Version,
            Githash = Githash,
            Archives = [.. Archives.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>version</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Version { get; set; } = "";

    /// <summary><c>githash</c>.</summary>
    [MemoryPackOrder(1)]
    public string Githash { get; set; } = "";

    /// <summary><c>archives</c>: by platform.</summary>
    [MemoryPackOrder(2)]
    public List<ProofProfileArchiveData> Archives { get; set; } = [];

    #endregion
}
