using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The allow-list of a module of a <c>replay</c> challenge: what a project's own challenge file holds beyond a theorem
/// with <c>sorry</c>, and why each entry is let in. Everything not named here is refused, and so is everything a text of
/// any kind is refused for (<see cref="ProofLangWords.REFUSED"/>, <see cref="ProofLangWords.REFUSED_ATTRIBUTES"/>, the
/// commands of a hash sign), wherever it stands: inside a structure, behind a modifier, in a chain of <c>... in</c>.
/// <para>
/// What holds, read in Lean's sources (4.36.0 and the 4.36.0-rc1 Carleson's revision uses) and in the libraries that
/// define each entry: while Lean reads an accepted module, it runs no code written in the module. Lean compiles a
/// computable definition (a <c>def</c>, an <c>abbrev</c>, an <c>instance</c>, a structure's default) but does not run
/// it; tactic blocks are only <c>by sorry</c> and one tactic of <see cref="TACTICS"/> (<see cref="ProofLangTacticRules"/>),
/// so no tactic is handed a term of the text to compile, run or evaluate; a notation's right-hand side holds no
/// antiquotation, a module no interpolated string, no native evaluation, and no open <c>Qq</c>
/// (<see cref="ProofLangModuleTokens"/>, <see cref="ProofLangScopedRunners"/>). What runs is code of the profile (Lean,
/// Mathlib and the libraries it rests on), given the text's terms as data.
/// </para>
/// <para>
/// These rules are not what keeps a machine safe: they refuse what can be named, and Lean is large. On Linux the
/// challenge's programs run in our sandbox; everywhere only the wall-clock cap bounds how long Lean works on an accepted
/// text, since an option of the text may raise Lean's own limits and code Lean interprets counts no heartbeats.
/// </para>
/// </summary>
internal static class ProofLangModuleWords
{
    #region Constants

    /// <summary>
    /// The first word of a file of Lean's module system (<c>Lean.Parser.Module.header</c>: <c>module</c>, then the
    /// imports). It makes the file a module: an import loads the public part of a module only, a declaration is private
    /// to the file unless the file says otherwise, and Lean checks the phases of compile-time code (a file without it is
    /// the less restricted one, and is admitted as well). It runs nothing: it changes what the elaboration sees, so that
    /// the challenge's terms are those of the project's own module.
    /// </summary>
    public const string MODULE = "module";

    /// <summary>The modifier that makes an import, a section or a declaration public in a module of the module system.</summary>
    public const string PUBLIC = "public";

    /// <summary>The modifier that keeps a declaration private to its file.</summary>
    public const string PRIVATE = "private";

    /// <summary>The word of <c>import all</c>, which a challenge does not take.</summary>
    public const string ALL = "all";

    /// <summary>The keyword of a class.</summary>
    public const string CLASS = "class";

    /// <summary>The keyword of an inductive type, and the second word of <c>class inductive</c>.</summary>
    public const string INDUCTIVE = "inductive";

    /// <summary>The keyword of a variable's command, the one command of a challenge that may be a prefix with <c>in</c> besides <c>open</c> and <c>set_option</c>.</summary>
    public const string VARIABLE = "variable";

    /// <summary>The keyword of the universes' command.</summary>
    public const string UNIVERSE = "universe";

    /// <summary>The keyword of a notation of Lean.</summary>
    public const string NOTATION = "notation";

    /// <summary>The keyword of a notation of Mathlib.</summary>
    public const string NOTATION3 = "notation3";

    /// <summary>The prefix of the options a module may switch off whatever their last part: a linter's.</summary>
    public const string LINTER = "linter.";

    /// <summary>The option that switches every linter on, which a module may not set.</summary>
    public const string LINTER_ALL = "linter.all";

    /// <summary>
    /// The commands a module may hold.
    /// <list type="bullet">
    /// <item><c>import</c>: the profile's modules and the challenge's earlier ones (the caller's list).</item>
    /// <item><c>theorem</c>: a statement, its body only <c>sorry</c> or <c>by sorry</c>; not compiled.</item>
    /// <item><c>def</c>, <c>abbrev</c>: a definition the statement needs; the comparator compares it with the
    /// project's. Lean compiles it unless it is <c>noncomputable</c>, and runs nothing of it. An <c>abbrev</c> is a
    /// <c>def</c> marked <c>@[reducible]</c> and <c>@[inline]</c>.</item>
    /// <item><c>instance</c>, named or anonymous: a definition registered for instance search, compiled as a
    /// <c>def</c>. Its priority is syntax Lean expands, not a term. The statement's instances are part of its
    /// term.</item>
    /// <item><c>structure</c>, <c>class</c>, <c>inductive</c>, <c>class inductive</c>: types the statement needs.
    /// Lean's own code makes and compiles their constructors, projections, recursors and auxiliaries; a field's
    /// default becomes a compiled definition, and a default <c>:= by tac</c> runs its tactic at every later use, so
    /// it is held to the tactic rule. A <c>deriving</c> clause is a command keyword of its own and stays refused: it
    /// runs a deriving handler of the library over the type, which no statement needs.</item>
    /// <item><c>open</c>, <c>namespace</c>, <c>section</c>, <c>end</c>, <c>variable</c>, <c>universe</c>: how
    /// names are read and bound. <c>open</c> and <c>namespace</c> also switch on the namespace's scoped syntax,
    /// attributes and instances: those of <see cref="ProofLangScopedReaders"/> and
    /// <see cref="ProofLangScopedRunners"/> are refused. A <c>variable</c>'s binder default is held to the tactic
    /// rule.</item>
    /// <item><c>export</c>: aliases of names in the current namespace (<c>Lean.Elab.Command.elabExport</c>).</item>
    /// <item><c>attribute</c>: attributes of <see cref="ATTRIBUTES"/> on declarations that exist.</item>
    /// <item><c>set_option</c>: an option of <see cref="OPTIONS"/> or a linter switched off (as a command, and as
    /// <c>... in</c>). A value is a literal, checked against the option's type, never evaluated.</item>
    /// <item><c>notation</c>, <c>notation3</c>: how later text reads, under the rule of their atoms
    /// (<see cref="ProofLangNotationRules"/>). Lean expands <c>notation</c> into a <c>syntax</c>, a
    /// <c>macro_rules</c> and an unexpander of its own templates, Mathlib's <c>notation3</c> into a <c>syntax</c>, a
    /// <c>macro_rules</c> and delaborators: compiled code of the library's making, which runs at every use of the
    /// notation and when a term is printed. The text gives atoms and a term; the term holds no antiquotation, which
    /// would be code of the text inside that macro. A module that defines one says so
    /// (<see cref="ProofLangModule.DefinesNotation"/>): the certificate tells its reader.</item>
    /// </list>
    /// </summary>
    public static readonly FrozenSet<string> COMMANDS = new[]
    {
        ProofLangWords.IMPORT, ProofLangWords.THEOREM, ProofLangWords.DEF, "abbrev", "instance", "structure", CLASS, INDUCTIVE, ProofLangWords.OPEN, ProofLangWords.NAMESPACE,
        ProofLangWords.SECTION, ProofLangWords.END, VARIABLE, UNIVERSE, "export", ProofLangWords.ATTRIBUTE, ProofLangWords.SET_OPTION, NOTATION, NOTATION3
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The commands that declare, which take the modifiers of a declaration.</summary>
    public static readonly FrozenSet<string> DECLARATIONS = new[] { ProofLangWords.THEOREM, ProofLangWords.DEF, "abbrev", "instance", "structure", CLASS, INDUCTIVE }
        .ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The modifiers a declaration may carry. <c>private</c>, <c>public</c>, <c>protected</c>: who sees the name.
    /// <c>noncomputable</c>: no code is compiled for the definition (not required: a computable definition is compiled,
    /// never run). Refused: <c>meta</c> (a definition compiled to run during elaboration, and <c>meta import</c>:
    /// nothing a challenge needs is of that phase), <c>unsafe</c>, <c>partial</c>, <c>nonrec</c>.
    /// </summary>
    public static readonly FrozenSet<string> DECLARATION_MODIFIERS = new[] { PRIVATE, PUBLIC, "protected", ProofLangWords.NONCOMPUTABLE }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The modifiers of a notation and an instance: in force in this file only, or where its namespace is open.</summary>
    public static readonly FrozenSet<string> SCOPE_MODIFIERS = new[] { "local", "scoped" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The modifiers of a section (<c>Lean.Parser.Command.sectionHeader</c>, <c>meta</c> aside): <c>@[expose] public noncomputable section</c>.</summary>
    public static readonly FrozenSet<string> SECTION_MODIFIERS = new[] { PUBLIC, ProofLangWords.NONCOMPUTABLE }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The attributes a module may use, in a list before a command (<c>@[...]</c>) and in the command
    /// <c>attribute [...]</c>, with at most one <c>local</c> or <c>scoped</c> before one. Each records a fact about a
    /// declaration or makes a theorem of it by the library's own code; none compiles the declaration, runs it, or
    /// registers code that runs later (an elaborator, a tactic, a macro, a delaborator, a simplification procedure,
    /// code run when a module loads, compiled code in a definition's place). Everything else is refused, and the
    /// four refused in every text stay refused in every place (<see cref="ProofLangWords.REFUSED_ATTRIBUTES"/>).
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
    /// The tactics a module's tactic block may be, alone and without arguments (beside <c>by sorry</c>), each a macro of
    /// the library that hands no term of the text to anything that compiles or runs it.
    /// <list type="bullet">
    /// <item><c>volume_tac</c>: Mathlib's <c>exact MeasureTheory.MeasureSpace.volume</c>, the default of a measure
    /// argument (Carleson's challenge needs it).</item>
    /// <item><c>infer_instance</c>: Lean's <c>exact inferInstance</c>, the usual default of an instance argument.</item>
    /// </list>
    /// </summary>
    public static readonly FrozenSet<string> TACTICS = new[] { "volume_tac", "infer_instance" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The options a module may set with <c>set_option</c> beside those every text may set
    /// (<see cref="ProofLangOptions.ALLOWED"/>) and a linter switched off: the options a challenge may be elaborated
    /// with (<see cref="ProofInputLimits.CHALLENGE_OPTIONS"/>), with values of their kind: a flag (<c>true</c> or
    /// <c>false</c>), or a whole number from 1 to the option's ceiling (<see cref="CEILINGS"/>). A linter's option takes
    /// only <c>false</c>: switching a linter off only removes work, while some linters read files of the machine or run
    /// tactics again; <c>linter.all</c> is refused. <c>autoImplicit true</c> is admitted: it changes how a statement
    /// reads (an unbound name becomes an implicit variable), and the certificate prints the text.
    /// </summary>
    public static readonly FrozenSet<string> OPTIONS = ProofInputLimits.CHALLENGE_OPTIONS.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The options of <see cref="OPTIONS"/> that are flags.</summary>
    public static readonly FrozenSet<string> FLAGS = new[] { "autoImplicit", "relaxedAutoImplicit" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The ceiling of each count option of <see cref="OPTIONS"/> a module may set. Never 0: for the two heartbeat options
    /// 0 lifts the limit. <c>maxHeartbeats</c> and <c>synthInstance.maxHeartbeats</c> up to
    /// <see cref="ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING"/>, a budget per command (or per instance problem), not a
    /// total. <c>maxRecDepth</c> up to <see cref="ProofInputLimits.CHALLENGE_REC_DEPTH_CEILING"/>: Lean's default is 512,
    /// and Mathlib's own proofs set at most 8,000; past such depths Lean exhausts its stack. <c>maxSynthPendingDepth</c>
    /// up to <see cref="ProofInputLimits.CHALLENGE_SYNTH_PENDING_DEPTH_CEILING"/>: Lean's default is 1 and Mathlib builds
    /// with 3; every level multiplies the search.
    /// </summary>
    public static readonly FrozenDictionary<string, long> CEILINGS = new Dictionary<string, long>
    {
        ["maxHeartbeats"] = ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING,
        ["synthInstance.maxHeartbeats"] = ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING,
        ["maxRecDepth"] = ProofInputLimits.CHALLENGE_REC_DEPTH_CEILING,
        ["maxSynthPendingDepth"] = ProofInputLimits.CHALLENGE_SYNTH_PENDING_DEPTH_CEILING
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// The characters no atom of a notation may hold. A notation adds its atoms to the tokens Lean reads every later
    /// text with, and Lean takes the longest token: an atom that holds one of these could make Lean read as code what
    /// this layer reads as a comment, a string, a character, a name between guillemets or behind a backtick, a command
    /// of a hash sign, a word with a percent sign, or one of its symbols of two characters (<c>:=</c>, <c>::</c>,
    /// <c>@[</c>, <c>&lt;-</c>, <c>//</c>), or the other way round. A backslash is refused too, so that an atom is what
    /// its string spells. Where an atom ends is held apart (<see cref="ProofLangNotationRules.IsAtom"/>); a brace in an
    /// atom is held apart by refusing interpolated strings in a module.
    /// </summary>
    public const string ATOM_REFUSED = "\"'`\u00ab\u00bb-/#%:@\\";

    /// <summary>
    /// The names of native evaluation at the profiles' revisions (Lean 4.36.0 and 4.36.0-rc1): the tactic
    /// <c>native_decide</c> (<c>Init.Tactics</c>), the field <c>native</c> of <c>decide</c>'s configuration
    /// (<c>decide +native</c>), and <c>Lean.Meta.nativeEqTrue</c>, which compiles a term, runs it and adds an axiom for
    /// its result. A module is refused for any of them as a part of a name, as a word or not. A configuration that sets
    /// the field without its name can only be given to a tactic, and the tactic rule keeps every such tactic out.
    /// </summary>
    public static readonly FrozenSet<string> NATIVE = new[] { "native_decide", "native", "nativeEqTrue" }.ToFrozenSet(StringComparer.Ordinal);

    #endregion
}
