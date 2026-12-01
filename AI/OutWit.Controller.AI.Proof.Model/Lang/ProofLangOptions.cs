using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The options a text may set with <c>set_option</c>: a closed list, by their full names. Every
/// other option is refused, whatever it is: the list is short on purpose, and what is not on
/// it needs no reason to be refused.
/// <para>
/// Each entry is an option that proofs of Mathlib's own sources set with <c>set_option ... in</c>
/// (a test on the build server counts them and holds every entry to a count above zero), and
/// that changes only how the elaborator looks for a proof or what it warns about: never a
/// limit of the check, never how the text is read, never what the kernel accepts.
/// </para>
/// </summary>
internal static class ProofLangOptions
{
    #region Constants

    /// <summary>
    /// The options a text may set.
    /// <list type="bullet">
    /// <item><c>backward.isDefEq.respectTransparency</c>, <c>....types</c>, <c>....instanceSearchTypes</c>:
    /// whether the check of definitional equality unfolds more than the transparency in force
    /// allows, as it did in earlier releases; the most frequent options of Mathlib's proofs.</item>
    /// <item><c>backward.defeqAttrib.useBackward</c>: whether <c>dsimp</c> also uses the theorems
    /// that hold by reflexivity only at the default transparency.</item>
    /// <item><c>fun_prop.projDefaultTransparency</c>: the earlier behaviour of <c>fun_prop</c> on
    /// projections.</item>
    /// <item><c>push_neg.use_distrib</c>, <c>contrapose.negate_iff</c>: the shape two tactics
    /// give a negated goal.</item>
    /// <item><c>linter.unusedVariables</c>, <c>linter.unusedTactic</c>, <c>linter.unreachableTactic</c>,
    /// <c>linter.unusedSimpArgs</c>, <c>linter.deprecated</c>: warnings that are on by default;
    /// a proof written elsewhere often carries the line that silences one.</item>
    /// </list>
    /// </summary>
    public static readonly FrozenSet<string> ALLOWED = new[]
    {
        "backward.isDefEq.respectTransparency", "backward.isDefEq.respectTransparency.types", "backward.isDefEq.respectTransparency.instanceSearchTypes",
        "backward.defeqAttrib.useBackward", "fun_prop.projDefaultTransparency", "push_neg.use_distrib", "contrapose.negate_iff",
        "linter.unusedVariables", "linter.unusedTactic", "linter.unreachableTactic", "linter.unusedSimpArgs", "linter.deprecated"
    }.ToFrozenSet(StringComparer.Ordinal);

    #endregion
}
