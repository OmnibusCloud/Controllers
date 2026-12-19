using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>The comparator's configuration as the run wrote it.</summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateComparatorData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateComparatorData other)
            return false;

        return ChallengeModule.Is(other.ChallengeModule)
               && SolutionModule.Is(other.SolutionModule)
               && TheoremNames.Is(other.TheoremNames)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && EnableNanoda.Is(other.EnableNanoda);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateComparatorData Clone()
    {
        return new ProofCertificateComparatorData
        {
            ChallengeModule = ChallengeModule,
            SolutionModule = SolutionModule,
            TheoremNames = [.. TheoremNames],
            PermittedAxioms = [.. PermittedAxioms],
            EnableNanoda = EnableNanoda
        };
    }

    #endregion

    #region Properties

    /// <summary><c>challenge_module</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string ChallengeModule { get; set; } = "";

    /// <summary><c>solution_module</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string SolutionModule { get; set; } = "";

    /// <summary><c>theorem_names</c>.</summary>
    [MemoryPackOrder(2)]
    public List<string> TheoremNames { get; set; } = [];

    /// <summary><c>permitted_axioms</c>.</summary>
    [MemoryPackOrder(3)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary><c>enable_nanoda</c>: false; the second kernel runs as its own verification.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public bool EnableNanoda { get; set; }

    #endregion
}
