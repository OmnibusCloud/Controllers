using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// Statement integrity: whether the comparator matched the project's theorems to the challenge, with
/// the matcher named, the count of independent matchers (0 in this version), and which verification
/// checked the statement.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateStatementData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateStatementData other)
            return false;

        return Result.Is(other.Result)
               && Matcher.Is(other.Matcher)
               && MatcherVersion.Is(other.MatcherVersion)
               && IndependentMatchers.Is(other.IndependentMatchers)
               && CheckedBy.Is(other.CheckedBy);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateStatementData Clone()
    {
        return new ProofCertificateStatementData
        {
            Result = Result,
            Matcher = Matcher,
            MatcherVersion = MatcherVersion,
            IndependentMatchers = IndependentMatchers,
            CheckedBy = CheckedBy
        };
    }

    #endregion

    #region Properties

    /// <summary><c>result</c>: <c>matched</c>, <c>mismatch</c>, <c>not_checked</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Result { get; set; } = "";

    /// <summary><c>matcher</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Matcher { get; set; } = "";

    /// <summary><c>matcher_version</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string MatcherVersion { get; set; } = "";

    /// <summary><c>independent_matchers</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int IndependentMatchers { get; set; }

    /// <summary>
    /// <c>checked_by</c>: <c>compare</c> (the full stage's comparator) or <c>statement_check</c> (the compiled
    /// form's check without kernels: a fast-only certificate, or a refusal that ended the job); null when the
    /// statement was not checked.
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string? CheckedBy { get; set; }

    #endregion
}
