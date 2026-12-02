using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// What a certificate claims: the main theorems with the axioms each uses, the challenge they are held
/// to, and the effective axiom policy.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateClaimData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateClaimData other)
            return false;

        return Theorems.Is(other.Theorems)
               && Challenge.Check(other.Challenge)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateClaimData Clone()
    {
        return new ProofCertificateClaimData
        {
            Theorems = [.. Theorems.Select(item => item.Clone())],
            Challenge = Challenge.Clone(),
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative
        };
    }

    #endregion

    #region Properties

    /// <summary><c>theorems</c>.</summary>
    [MemoryPackOrder(0)]
    public List<ProofTheoremData> Theorems { get; set; } = [];

    /// <summary><c>challenge</c>.</summary>
    [MemoryPackOrder(1)]
    public ProofCertificateChallengeData Challenge { get; set; } = new();

    /// <summary><c>permitted_axioms</c>: the policy as the comparator got it; empty: no axiom at all.</summary>
    [MemoryPackOrder(2)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary><c>allow_native</c>: whether native-evaluation axioms were permitted (<c>sorryAx</c> never is).</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public bool AllowNative { get; set; }

    #endregion
}
