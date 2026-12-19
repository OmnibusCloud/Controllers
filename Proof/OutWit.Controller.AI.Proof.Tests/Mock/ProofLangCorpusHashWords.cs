using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The commands of a hash sign, each in every place the corpus asks for: as a command behind
/// the declaration, inside a tactic block, behind an unclosed bracket of each kind, behind a
/// comment that ends the line, on the line the declaration ends on, glued to more letters and
/// glued behind a name; and where it is text and passes: in a comment, a nested comment, a
/// string, a raw string, a name between guillemets. Beside them stand the honest uses of a hash
/// sign that are no command: the number of elements of a finite set, a name that only starts like a command.
/// <para>
/// The table is written out here and not taken from the package, so that an entry dropped from
/// the package's table fails its cases.
/// </para>
/// </summary>
internal static class ProofLangCorpusHashWords
{
    #region Constants

    /// <summary>Every command of a hash sign the package's table holds.</summary>
    public static readonly string[] WORDS =
    [
        "#check", "#check_assertions", "#check_failure", "#check_simp", "#check_tactic", "#check_tactic_failure", "#discr_tree_key", "#discr_tree_simp_key",
        "#dump_async_env_state", "#eval", "#eval!", "#exit", "#grind_lint", "#guard", "#guard_expr", "#guard_msgs", "#guard_panic", "#import_path", "#info_trees",
        "#postprocess_traces", "#print", "#reduce", "#show_deprecated_modules", "#synth", "#time", "#version", "#where", "#widget", "#with_exporting",
        "#aesop_rules", "#aesop_stats", "#browse", "#checkh", "#checkh'", "#collapse", "#copy", "#demo", "#demo1", "#expr_graph", "#find_home", "#foo", "#go_to", "#help",
        "#html", "#import_diff", "#instances", "#leansearch", "#lint", "#list_linters", "#loogle", "#min_imports", "#my_test", "#norm_imports", "#pretty_current_imports",
        "#redundant_imports", "#reexport", "#sample", "#search", "#show_decl_needs", "#show_imports", "#show_unused", "#statesearch", "#test",
        "#transitivelyRequiredModules_test", "#unused_transitive_imports",
        "#adaptation_note", "#allow_unused_tactic", "#check'", "#check_copyright", "#check_title", "#clear_deprecations", "#click_suggestions", "#computability", "#conv",
        "#count_heartbeats", "#count_heartbeats!", "#create_deprecated_module", "#defeq_abuse", "#deprecate", "#dlmf_tags", "#ensure_defeq", "#explode", "#find",
        "#find_deleted_files", "#find_syntax", "#find_syntax_add", "#guard_computable", "#import_bumps", "#kerodon_tags", "#lmfdb_tags", "#log_keys", "#long_instances", "#long_names",
        "#norm_num", "#oeis_tags", "#parse", "#pibase_tags", "#print_fun_prop_theorems", "#pull", "#push", "#push_discr_tree", "#reset_min_imports", "#rw??", "#show_kind",
        "#show_new_reserved", "#simp", "#stacks_tags", "#string_diagram", "#trans_imports", "#unfold?", "#whats_new", "#whnf", "#whnfR", "#wikidata_tags",
        "#wit_proof_measure", "#wit_proof_report"
    ];

    /// <summary>What an entry is glued to: letters that no entry goes on with, so that the entry is the longest one the text starts with.</summary>
    public const string GLUED = "zzq";

    private const string TACTICS = "theorem foo (n : Nat) : n + 0 = n := by\n  simp\n  ";
    private const string TERM = "theorem foo (n : Nat) : n + 0 = n := by exact f ";
    private static readonly (string Symbol, string Name)[] BRACKETS = [("(", "round"), ("[", "square"), ("{", "curly"), ("\u27e8", "angle")];

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>Every entry in every place, and the honest uses of a hash sign.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        foreach (var word in WORDS)
        {
            yield return Refused($"{word} as a command behind the declaration", $"{ProofLangRuns.DECLARATION}\n{word} x", 2, word);
            yield return Refused($"{word} inside a tactic block", $"{TACTICS}{word} x\n  rfl", 3, word);
            yield return Refused($"{word} behind a comment that ends the line", $"{ProofLangRuns.DECLARATION} -- done\n{word} x", 2, word);
            yield return Refused($"{word} on the line the declaration ends on", $"{ProofLangRuns.DECLARATION} {word} x", 1, word);
            foreach (var (bracket, name) in BRACKETS)
                yield return Refused($"{word} behind an unclosed {name} bracket", $"{TERM}{bracket} a\n{word} x", 2, word);

            yield return Refused($"{word} glued to more letters", $"{ProofLangRuns.DECLARATION}\n{word}{GLUED} x", 2, word);
            yield return Refused($"{word} glued behind a name", $"{TERM}a{word} x", 1, word);

            yield return Accepted($"{word} in a comment", $"{ProofLangRuns.DECLARATION} -- {word} x");
            yield return Accepted($"{word} in a nested comment", $"{ProofLangRuns.DECLARATION} /- a /- {word} x -/ b -/");
            yield return Accepted($"{word} in a string", $"{TERM}\"{word} x\"");
            yield return Accepted($"{word} in a raw string", $"{TERM}r#\"{word} \" x\"#");
            yield return Accepted($"{word} as a name between guillemets", $"{TERM}\u00ab{word}\u00bb");
        }
    }

    /// <summary>The honest uses of a hash sign, and the texts that only look like a command.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Honest()
    {
        yield return Accepted("the number of elements of a finite set", $"{TERM}(#s)");
        yield return Accepted("the number of elements of another one", $"{TERM}(#t + #s)");
        yield return Accepted("the number of elements of a type with a Greek name", $"{TERM}(#\u03b1)");
        yield return Accepted("the number of elements of a set in parentheses", $"{TERM}(#(s \u2229 t))");
        yield return Accepted("a hash sign before a capital letter, on a line of its own", "by\n  have h : 0 \u2264\n#S := by simp\n  exact h");
        yield return Accepted("a name that starts like a command of a hash sign and ends before it does", $"{TERM}(#eva + #chec + #prin)");
        yield return Accepted("a hash sign, a blank, and the word of a command", $"{TERM}(# eval)");
        yield return Accepted("a hash sign and a name between guillemets", $"{TERM}(#\u00abeval\u00bb)");
        yield return Accepted("a hash sign and a number", $"{TERM}(5#8)");
        yield return Refused("a name that goes on behind the word of a command", $"{TERM}(#evaluation)", 1, "#eval");
        yield return Refused("the longest command the text starts with is the one refused", $"{TERM}(#check_tactic_failures)", 1, "#check_tactic_failure");
        yield return Refused("a command with a mark behind its word", $"{TERM}(#eval! 1)", 1, "#eval!");
        yield return Refused("a command, a dot and a name", $"{TERM}(#print.foo)", 1, "#print");
        yield return Refused("a command directly behind a hash sign", $"{TERM}(##eval 1)", 1, "#eval");
    }

    #endregion

    #region Tools

    private static ProofLangCase Refused(string idea, string text, int line, string construct)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, ProofRefusalCodes.COMMAND_NOT_ALLOWED, line, construct);
    }

    private static ProofLangCase Accepted(string idea, string text)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, ProofLangCase.ACCEPTED);
    }

    #endregion
}
