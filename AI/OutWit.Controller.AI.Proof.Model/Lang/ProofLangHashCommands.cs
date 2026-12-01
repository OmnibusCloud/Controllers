using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The commands whose keyword starts with a hash sign (<c>#eval</c>), as a table.
/// <para>
/// A hash sign starts no name in Lean. At one, Lean's reader of tokens takes the longest token
/// of its table that the text starts with there, whatever follows it: <c>#evalfoo</c> is the
/// token <c>#eval</c> and the name <c>foo</c>, and <c>#s</c>, where no token but the sign
/// itself matches, is the sign and the name <c>s</c> (Mathlib's notation for the number of
/// elements of a finite set). So a hash command is here what it is to Lean: an entry of this
/// table that the text starts with at a hash sign, glued to more letters or not.
/// </para>
/// <para>
/// The table holds every token of that shape (a hash sign, then a word) that a reading of the
/// sources found declared as syntax: in Lean's own sources at the release Mathlib is built
/// with, in the libraries Mathlib's manifest pins, and in Mathlib's repository, each at the
/// commit the tests pin, test folders and scripts included. A test on the build server reads
/// those sources again and holds the table to what they declare. A library the table was not
/// read from can declare a hash command the table does not hold.
/// </para>
/// </summary>
internal static class ProofLangHashCommands
{
    #region Constants

    /// <summary>The sign every entry starts with.</summary>
    public const char HASH = '#';

    /// <summary>The hash commands Lean's own sources declare.</summary>
    public static readonly string[] OF_LEAN =
    [
        "#check", "#check_assertions", "#check_failure", "#check_simp", "#check_tactic", "#check_tactic_failure", "#discr_tree_key", "#discr_tree_simp_key",
        "#dump_async_env_state", "#eval", "#eval!", "#exit", "#grind_lint", "#guard", "#guard_expr", "#guard_msgs", "#guard_panic", "#import_path", "#info_trees",
        "#postprocess_traces", "#print", "#reduce", "#show_deprecated_modules", "#synth", "#time", "#version", "#where", "#widget", "#with_exporting"
    ];

    /// <summary>The hash commands that the libraries Mathlib rests on declare, and Lean does not.</summary>
    public static readonly string[] OF_LIBRARIES =
    [
        "#aesop_rules", "#aesop_stats", "#browse", "#checkh", "#checkh'", "#collapse", "#copy", "#demo", "#demo1", "#expr_graph", "#find_home", "#foo", "#go_to", "#help",
        "#html", "#import_diff", "#instances", "#leansearch", "#lint", "#list_linters", "#loogle", "#min_imports", "#my_test", "#norm_imports", "#pretty_current_imports",
        "#redundant_imports", "#reexport", "#sample", "#search", "#show_decl_needs", "#show_imports", "#show_unused", "#statesearch", "#test",
        "#transitivelyRequiredModules_test", "#unused_transitive_imports"
    ];

    /// <summary>The hash commands that Mathlib's repository declares, and neither Lean nor those libraries.</summary>
    public static readonly string[] OF_MATHLIB =
    [
        "#adaptation_note", "#allow_unused_tactic", "#check'", "#check_copyright", "#check_title", "#clear_deprecations", "#click_suggestions", "#computability", "#conv",
        "#count_heartbeats", "#count_heartbeats!", "#create_deprecated_module", "#defeq_abuse", "#deprecate", "#dlmf_tags", "#ensure_defeq", "#explode", "#find",
        "#find_deleted_files", "#find_syntax", "#find_syntax_add", "#guard_computable", "#import_bumps", "#kerodon_tags", "#lmfdb_tags", "#log_keys", "#long_instances", "#long_names",
        "#norm_num", "#oeis_tags", "#parse", "#pibase_tags", "#print_fun_prop_theorems", "#pull", "#push", "#push_discr_tree", "#reset_min_imports", "#rw??", "#show_kind",
        "#show_new_reserved", "#simp", "#stacks_tags", "#string_diagram", "#trans_imports", "#unfold?", "#whats_new", "#whnf", "#whnfR", "#wikidata_tags"
    ];

    /// <summary>The controller's own commands in the text an item becomes: a text of an item holds neither.</summary>
    public static readonly string[] OWN = [ProofLangPrelude.MEASURE, ProofLangPrelude.REPORT];

    /// <summary>Every entry.</summary>
    public static readonly FrozenSet<string> ALL = OF_LEAN.Concat(OF_LIBRARIES).Concat(OF_MATHLIB).Concat(OWN).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The length of the longest entry.</summary>
    private static readonly int LONGEST = ALL.Max(entry => entry.Length);

    #endregion

    #region Functions

    /// <summary>
    /// The hash command a text starts with, as Lean's reader of tokens takes it: the longest
    /// entry of the table that the text starts with, whatever follows it.
    /// </summary>
    /// <param name="text">A text that starts with a hash sign.</param>
    /// <returns>The length of that entry; 0 when the text starts with none.</returns>
    public static int Match(ReadOnlySpan<char> text)
    {
        // An entry is a hash sign and characters of this kind: no longer stretch can be one.
        var length = 1;
        while (length < text.Length && length < LONGEST && IsOfAnEntry(text[length]))
            length++;

        var lookup = ALL.GetAlternateLookup<ReadOnlySpan<char>>();
        for (; length > 1; length--)
        {
            if (lookup.Contains(text[..length]))
                return length;
        }

        return 0;
    }

    /// <summary>Whether a character can stand in an entry behind its hash sign.</summary>
    /// <param name="unit">The character.</param>
    /// <returns>True for a letter of ASCII, a digit, an underscore, an apostrophe, and the two marks a keyword ends with.</returns>
    public static bool IsOfAnEntry(char unit)
    {
        return char.IsAsciiLetterOrDigit(unit) || unit is '_' or '\'' or '!' or '?';
    }

    #endregion
}
