using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The rule of an axiom policy's list, the same for both kinds of options: at most
/// <see cref="MAX_AXIOMS"/> entries, each a Lean name of plain parts. An empty list is a policy of
/// its own (no axiom at all); <c>sorryAx</c> may stand in it and is refused all the same, by the
/// run, not by this rule.
/// </summary>
internal static class ProofAxiomPolicyRules
{
    #region Constants

    /// <summary>The most names a policy lists.</summary>
    public const int MAX_AXIOMS = 64;

    /// <summary>The sentence of a list out of range.</summary>
    public const string PROBLEM = "'permitted_axioms' must be a list of at most 64 Lean names";

    #endregion

    #region Functions

    /// <summary>Whether a policy's list is in range.</summary>
    /// <param name="axioms">The list; null is out of range.</param>
    /// <returns>True for at most <see cref="MAX_AXIOMS"/> names, each a Lean name of plain parts.</returns>
    public static bool InRange(List<string>? axioms)
    {
        return axioms is { Count: <= MAX_AXIOMS } && axioms.All(axiom => axiom is not null && ProofLangNameRules.Check(axiom) is null);
    }

    #endregion
}
