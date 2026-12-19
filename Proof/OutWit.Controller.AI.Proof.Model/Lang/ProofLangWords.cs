using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The words of Lean the language layer knows by their spelling, each list in one place: the
/// keywords that start a command, the modifiers that stand before one, the words a text is
/// refused for, the attributes it may use and those it is refused for, and the few spellings the lexer needs to read a
/// quote the way Lean does. The commands of a hash sign are a table of their own
/// (<see cref="ProofLangHashCommands"/>), and so are the options a text may set
/// (<see cref="ProofLangOptions"/>).
/// <para>
/// A command keyword is a table and not a rule: Lean's own commands, those of Mathlib that a
/// reading of all of Mathlib's sources found at the start of a line, and those that the token
/// table of the profile's environment holds as the first token of a command and that reading did
/// not meet (a test on the build server holds the table to that token table). A library can add a
/// command this table does not hold; such a command is then not cut off from the text before it.
/// </para>
/// </summary>
internal static class ProofLangWords
{
    #region Constants

    /// <summary>The keyword of the one command a <c>check</c> challenge is.</summary>
    public const string THEOREM = "theorem";

    /// <summary>Mathlib's other keyword for a theorem.</summary>
    public const string LEMMA = "lemma";

    /// <summary>The keyword of a definition.</summary>
    public const string DEF = "def";

    /// <summary>The modifier a definition of a <c>replay</c> challenge may carry.</summary>
    public const string NONCOMPUTABLE = "noncomputable";

    /// <summary>The keyword that names the modules a module rests on.</summary>
    public const string IMPORT = "import";

    /// <summary>A command that is also a prefix of a term, a tactic block or a command: <c>open ... in</c>.</summary>
    public const string OPEN = "open";

    /// <summary>A command that is also a prefix of a term, a tactic block or a command: <c>set_option ... in</c>.</summary>
    public const string SET_OPTION = "set_option";

    /// <summary>The word that ends a prefix.</summary>
    public const string IN = "in";

    /// <summary>The command that sets attributes on declarations that exist.</summary>
    public const string ATTRIBUTE = "attribute";

    /// <summary>The keywords of the commands that open and close a scope.</summary>
    public const string NAMESPACE = "namespace";

    /// <summary>A scope without a name of its own in what it declares.</summary>
    public const string SECTION = "section";

    /// <summary>The keyword that closes a scope.</summary>
    public const string END = "end";

    /// <summary>The first part of a name that is read from the root, whatever namespace is open.</summary>
    public const string ROOT = "_root_";

    /// <summary>The term a challenge has in place of a proof.</summary>
    public const string SORRY = "sorry";

    /// <summary>The keyword that starts a tactic proof.</summary>
    public const string BY = "by";

    /// <summary>The sign that makes a word of a name and the sign itself (<c>eval%</c>).</summary>
    public const char PERCENT = '%';

    /// <summary>The keywords that start a declaration.</summary>
    public static readonly FrozenSet<string> DECLARATIONS = new[]
    {
        THEOREM, LEMMA, DEF, "abbrev", "instance", "example", "structure", "class", "inductive", "coinductive", "opaque", "axiom", "alias", "irreducible_def", "proof_wanted"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The keywords that start a command of Lean itself, declarations aside.</summary>
    private static readonly string[] CORE_COMMANDS =
    [
        NAMESPACE, SECTION, END, OPEN, "export", "universe", "variable", "include", "omit", "mutual", SET_OPTION, ATTRIBUTE, IMPORT, "deriving",
        "syntax", "macro", "macro_rules", "elab", "elab_rules", "notation", "infix", "infixl", "infixr", "prefix", "postfix", "declare_syntax_cat", "binder_predicate",
        "initialize", "builtin_initialize", "run_cmd", "run_elab", "run_meta", "unif_hint", "add_decl_doc", "init_quot", "unlock_limits", "seal", "unseal", "recall",
        "reprove", "recommended_spelling", "register_builtin_option", "register_option", "register_simp_attr", "register_label_attr", "register_grind_attr",
        "register_sym_simp_attr", "register_sym_simp", "register_sym_dsimp", "register_linter_set", "register_error_explanation", "register_tactic_tag",
        "register_try?_tactic", "tactic_extension", "simproc", "dsimproc", "simproc_decl", "dsimproc_decl", "cbv_simproc", "cbv_simproc_decl", "builtin_simproc",
        "builtin_dsimproc", "builtin_simproc_decl", "builtin_dsimproc_decl", "builtin_cbv_simproc", "builtin_cbv_simproc_decl", "simproc_pattern%",
        "builtin_simproc_pattern%", "cbv_simproc_pattern%", "builtin_cbv_simproc_pattern%", "grind_pattern", "grind_propagator", "builtin_grind_propagator",
        "grind_annotated", "init_grind_norm", "reset_grind_attrs%", "gen_injective_theorems%", "declare_simp_like_tactic", "declare_config_elab",
        "declare_command_config_elab", "declare_term_config_elab", "declare_core_config_elab", "declare_config_elab_legacy", "declare_command_config_elab_legacy",
        "def_eval_config_item", "docs_to_verso", "deprecated_module", "deprecated_syntax", "assert_not_exists", "assert_not_imported", "show_panel_widgets",
        "with_weak_namespace", "norm_cast_add_elim", "test_extern", "set_library_suggestions", "postprocess_traces", "store_traces_as",

        // Macros of Lean's own library that declare in bulk: theorems, instances, simplification procedures, evaluators
        // of the simplifier, the elaborator of a quotation of syntax. The reading of Mathlib's sources does not meet them;
        // the profile's token table holds them as commands. A command a text may not hold, wherever it stands.
        "declare_bitwise_int_theorems", "declare_bitwise_uint_theorems", "declare_decidable_int_quantifiers", "declare_decidable_uint_quantifiers",
        "declare_eval_bin", "declare_eval_bin_bitwise", "declare_eval_bin_bool_pred", "declare_int_theorems", "declare_sint_simprocs", "declare_uint_simprocs",
        "declare_uint_theorems", "elab_stx_quot"
    ];

    /// <summary>The keywords that start a command of Mathlib or of a library Mathlib rests on.</summary>
    private static readonly string[] LIBRARY_COMMANDS =
    [
        "notation3", "library_note", "suppress_compilation", "unsuppress_compilation", "initialize_simps_projections", "add_aesop_rules", "erase_aesop_rules",
        "declare_aesop_rule_sets", "assert_no_sorry", "unset_option", "sudo", "compile_inductive%", "compile_def%", "mk_iff_of_inductive_prop", "extend_docs",
        "register_hint", "variable?", "to_dual_for", "to_dual_name_hint", "to_dual_insert_cast", "to_dual_insert_cast_fun", "insert_to_dual_translation",
        "insert_to_additive_translation", "to_additive_name_hint", "name_poly_vars", "name_power_vars", "lrat_proof", "allow_unused_tactic",
        "guard_min_heartbeats", "theorem_wanted", "instance_wanted", "def_wanted",

        // Mathlib's deprecated spellings of commands it now has under other names: `deprecate to` (`#deprecate to`),
        // `variables` (`variable`), `whatsnew in` (`#whats_new in`). Mathlib's sources do not start a line with them; the
        // profile's token table holds them as commands.
        "deprecate", "variables", "whatsnew"
    ];

    /// <summary>Every keyword that starts a command.</summary>
    public static readonly FrozenSet<string> COMMANDS = CORE_COMMANDS.Concat(LIBRARY_COMMANDS).Concat(DECLARATIONS).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The words that stand before a command's keyword and belong to the command.</summary>
    public static readonly FrozenSet<string> MODIFIERS = new[]
    {
        "private", "protected", "public", NONCOMPUTABLE, "unsafe", "partial", "nonrec", "meta", "local", "scoped"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The words a text is refused for wherever they stand outside a comment and a string: they
    /// run code while Lean reads the text, change what later text means, bring in what the text
    /// was not given (a file of the machine: <c>include_str</c>, <c>bv_check</c>), start a
    /// process or open a connection (the external solver of <c>bv_decide</c>, the debugging
    /// server of <c>idbg</c>), or hand text to a reader of its own (<c>html%</c>, <c>jsx%</c>).
    /// Qq's <c>by_elabq</c> and <c>run_tacq</c>, the twins of <c>by_elab</c> and <c>run_tac</c>,
    /// are refused with them, though only an open <c>Qq</c> turns them on.
    /// </summary>
    public static readonly FrozenSet<string> REFUSED = new[]
    {
        "run_cmd", "run_elab", "run_meta", "run_tac", "by_elab", "eval%", "elab", "elab_rules", "macro", "macro_rules", "syntax", "notation", "infix", "infixl", "infixr",
        "prefix", "postfix", "notation3", "initialize", "builtin_initialize", "axiom", "unsafe", IMPORT, "html%", "include_str", "bv_decide", "bv_decide?", "bv_check",
        "idbg", "jsx%", "by_elabq", "run_tacq"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The attributes a text of any kind may use, in every list of attributes (<c>@[...]</c> before a declaration, on a
    /// <c>where</c> or <c>let rec</c> declaration of a proof, and the command <c>attribute [...]</c>), with at most one
    /// <c>local</c> or <c>scoped</c> before one (<see cref="ProofLangAttributeRules"/>). Each records a fact about a
    /// declaration or makes a theorem of it by the library's own code; none compiles the declaration, runs it, or
    /// registers code that runs later (an elaborator of commands, terms or tactics, a macro, a delaborator, an
    /// unexpander, a simplification procedure, a linter, an extension of a tactic, code run when a module loads,
    /// compiled code in a definition's place). Everything else is refused, and the four of
    /// <see cref="REFUSED_ATTRIBUTES"/> stay refused wherever they stand in a list.
    /// <list type="bullet">
    /// <item><c>simp</c>: the declaration's equations become rewrite rules of <c>simp</c>.</item>
    /// <item><c>instance</c>: the declaration joins instance search.</item>
    /// <item><c>reducible</c>, <c>implicit_reducible</c>: how far the elaborator unfolds the definition
    /// (<c>Lean.ReducibilityAttrs</c>).</item>
    /// <item><c>expose</c>: the module system shows the definition's body to the modules that import it.</item>
    /// <item><c>fun_prop</c>: Mathlib's <c>fun_prop</c> learns the declaration (<c>Mathlib.Tactic.FunProp.Attr</c>:
    /// it reads the declaration's type).</item>
    /// <item><c>mk_iff</c>: Mathlib makes the theorem <c>..._iff</c> of an inductive proposition
    /// (<c>Mathlib.Tactic.MkIffOfInductiveProp</c>).</item>
    /// <item><c>nolint</c>: Batteries' linters skip the declaration (a parameter of names, stored).</item>
    /// <item><c>ext</c>: Lean makes the extensionality theorems of a structure, or records one
    /// (<c>Lean.Elab.Tactic.Ext</c>).</item>
    /// </list>
    /// </summary>
    public static readonly FrozenSet<string> ATTRIBUTES = new[] { "simp", "instance", "reducible", "implicit_reducible", "expose", "fun_prop", "mk_iff", "nolint", "ext" }
        .ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The attributes a text is refused for, wherever they stand in a list of attributes: two
    /// put compiled code in place of a definition, two run a definition when a module is loaded.
    /// </summary>
    public static readonly FrozenSet<string> REFUSED_ATTRIBUTES = new[] { "extern", "implemented_by", "init", "builtin_init" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Words of Lean's terms that are no names: a name a caller hands in may be none of them,
    /// nor a command keyword, a modifier or a refused word.
    /// </summary>
    public static readonly FrozenSet<string> RESERVED = new[]
    {
        "at", BY, "calc", "do", "else", "exists", "forall", "from", "fun", "have", "hiding", "if", IN, "let", "match", "mut", "nofun", "nomatch", "renaming", "return",
        "show", SORRY, "suffices", "then", "using", "where", "with", "for", "unless", "try", "catch", "finally", "Prop", "Sort", "Type"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The words directly before a quote that make the string an interpolated one.</summary>
    public static readonly FrozenSet<string> INTERPOLATING = new[] { "s!", "m!", "f!" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The symbols an apostrophe directly behind them belongs to, in every file. Lean's own: the
    /// index with a proof (<c>a[i]'h</c>), the dependent pair, the product and the sum of
    /// propositions. Mathlib's, as a reading of all its sources found them: the preimage, the
    /// infinite sum and product, the shift of a morphism, the lexicographic sum, the dependent
    /// composition and the two orders of monomials. A notation that holds only where its
    /// namespace is opened is not among them: the text alone does not say whether it is. Behind
    /// any other symbol an apostrophe is read as Lean itself reads it, as the start of a
    /// character literal, and when that cannot be, the reading is not sure.
    /// </summary>
    public static readonly string[] APOSTROPHE_BEHIND =
    [
        "]", "\u03a3", "\u00d7", "\u2295",
        "\u207b\u00b9", "\u2211", "\u220f", "\u27e7", "\u03a3\u2097", "\u2218", "\u227a", "\u227c"
    ];

    /// <summary>
    /// The attribute words behind which Mathlib reads a tag of digits and capital letters with a
    /// reader of its own (<c>@[stacks 0BC3]</c>): a tag that starts with a digit is no number.
    /// </summary>
    public static readonly FrozenSet<string> TAGGED = new[] { "stacks", "kerodon" }.ToFrozenSet(StringComparer.Ordinal);

    #endregion
}
