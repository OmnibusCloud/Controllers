using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The allow-list of a module of a <c>replay</c> challenge: what a project's own challenge file holds beyond a theorem
/// with <c>sorry</c>, and why each entry is let in. Everything not named here is refused, and so is everything a text of
/// any kind is refused for (<see cref="ProofLangWords.REFUSED"/>, <see cref="ProofLangWords.REFUSED_ATTRIBUTES"/>, the
/// commands of a hash sign), wherever it stands: inside a structure, behind a modifier, in a chain of <c>... in</c>.
/// <para>
/// The measure of each entry, read in Lean's sources (4.36.0, and the revisions the kits use) and in the libraries that
/// define it: while Lean reads the text, the entry runs no code of the text's own, reads or writes nothing outside the
/// elaboration, and opens no process or connection. What an entry runs is code of the profile (Lean, Mathlib and the
/// libraries it rests on), given the text's terms as data. A definition's body may be any term that names no native
/// evaluation (<see cref="NATIVE"/>): a term is what a statement is made of.
/// </para>
/// </summary>
internal static class ProofLangModuleWords
{
    #region Constants

    /// <summary>
    /// The first word of a file of Lean's module system (<c>Lean.Parser.Module.header</c>: <c>module</c>, then the
    /// imports). It makes the file a module: an import loads the public part of a module only, and a declaration is
    /// private to the file unless the file says otherwise. It runs nothing: it changes what the elaboration sees, so
    /// that the challenge's terms are those of the project's own module.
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

    /// <summary>The prefix of the options a module may set whatever their last part: a linter's.</summary>
    public const string LINTER = "linter.";

    /// <summary>
    /// The commands a module may hold.
    /// <list type="bullet">
    /// <item><c>import</c>: the profile's modules and the challenge's earlier ones (the caller's list).</item>
    /// <item><c>theorem</c>: a statement, its body only <c>sorry</c> or <c>by sorry</c>.</item>
    /// <item><c>def</c>, <c>abbrev</c>: a definition the statement needs (an <c>abbrev</c> is a reducible
    /// <c>def</c>); the comparator compares it with the project's.</item>
    /// <item><c>instance</c>, named or anonymous: a definition registered for instance search. The statement's
    /// instances are part of its term.</item>
    /// <item><c>structure</c>, <c>class</c>, <c>inductive</c>, <c>class inductive</c>: types the statement needs.
    /// Lean's own code makes their constructors, projections and recursors; a <c>deriving</c> clause is a command
    /// keyword of its own and stays refused (a deriving handler compiles code).</item>
    /// <item><c>open</c>, <c>namespace</c>, <c>section</c>, <c>end</c>, <c>variable</c>, <c>universe</c>: how
    /// names are read and bound.</item>
    /// <item><c>export</c>: aliases of names in the current namespace (<c>Lean.Elab.Command.elabExport</c>).</item>
    /// <item><c>attribute</c>: attributes of <see cref="ATTRIBUTES"/> on declarations that exist.</item>
    /// <item><c>set_option</c>: an option of <see cref="OPTIONS"/> or a linter's (as a command, and as
    /// <c>... in</c>).</item>
    /// <item><c>notation</c>, <c>notation3</c>: how later text reads, under the rule of their atoms
    /// (<see cref="ATOM_REFUSED"/>). Lean expands <c>notation</c> into a <c>syntax</c> and a <c>macro_rules</c> of
    /// its own making, and Mathlib's <c>notation3</c> also a pretty printer: the text gives atoms and a term, never
    /// code. A module that defines one says so (<see cref="ProofLangModule.DefinesNotation"/>): the certificate
    /// tells its reader.</item>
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
    /// <c>noncomputable</c>: no code is compiled for the definition. Refused: <c>meta</c> (a definition compiled to
    /// run during elaboration, and <c>meta import</c>: nothing a challenge needs is of that phase, so no proof that
    /// nothing can run one is needed), <c>unsafe</c>, <c>partial</c>, <c>nonrec</c>.
    /// </summary>
    public static readonly FrozenSet<string> DECLARATION_MODIFIERS = new[] { PRIVATE, PUBLIC, "protected", ProofLangWords.NONCOMPUTABLE }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The modifiers of a notation and an instance: in force in this file only, or where its namespace is open.</summary>
    public static readonly FrozenSet<string> SCOPE_MODIFIERS = new[] { "local", "scoped" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The modifiers of a section (<c>Lean.Parser.Command.sectionHeader</c>, <c>meta</c> aside): <c>@[expose] public noncomputable section</c>.</summary>
    public static readonly FrozenSet<string> SECTION_MODIFIERS = new[] { PUBLIC, ProofLangWords.NONCOMPUTABLE }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The attributes a module may use, in a list before a command (<c>@[...]</c>) and in the command
    /// <c>attribute [...]</c>, with <c>local</c> or <c>scoped</c> before one or not. Each records a fact about a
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
    /// The options a module may set with <c>set_option</c> beside those every text may set
    /// (<see cref="ProofLangOptions.ALLOWED"/>) and a linter's: the options a challenge may be elaborated with
    /// (<see cref="ProofInputLimits.CHALLENGE_OPTIONS"/>), with values of their kind: <c>true</c> or <c>false</c>, or a
    /// whole number from 1 to <see cref="ProofInputLimits.CHALLENGE_MAX_HEARTBEATS"/> (never 0, which lifts a limit).
    /// A linter's option takes <c>true</c> or <c>false</c>: a linter reads the elaborated commands and warns, nothing more.
    /// </summary>
    public static readonly FrozenSet<string> OPTIONS = ProofInputLimits.CHALLENGE_OPTIONS.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The options of <see cref="OPTIONS"/> that are flags.</summary>
    public static readonly FrozenSet<string> FLAGS = new[] { "autoImplicit", "relaxedAutoImplicit" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// The characters no atom of a notation may hold. A notation adds its atoms to the tokens Lean reads every later
    /// text with, and Lean takes the longest token: an atom that holds one of these could make Lean read as code what
    /// this layer reads as a comment, a string, a character, a name between guillemets or behind a backtick, a command
    /// of a hash sign, a word with a percent sign, or one of its symbols of two characters (<c>:=</c>, <c>::</c>,
    /// <c>@[</c>, <c>&lt;-</c>, <c>//</c>), or the other way round. Without them an atom only joins characters the
    /// layer reads the same either way. A backslash is refused too, so that an atom is what its string spells.
    /// </summary>
    public const string ATOM_REFUSED = "\"'`\u00ab\u00bb-/#%:@\\";

    /// <summary>
    /// The names that make Lean run compiled code of the text while it reads the text: <c>native_decide</c> and the
    /// option <c>native</c> of <c>decide</c> (<c>decide +native</c>), and the native reduction they rest on
    /// (<c>Lean.reduceBool</c>, <c>Lean.reduceNat</c>, <c>Lean.ofReduceBool</c>, <c>Lean.ofReduceNat</c>,
    /// <c>Lean.trustCompiler</c>). A definition's body, an instance's and a structure's default argument are terms like
    /// any other; through these a term would have the text's own definitions compiled and run. A module is refused for
    /// any of them as a part of a name, as a word or not.
    /// </summary>
    public static readonly FrozenSet<string> NATIVE = new[] { "native_decide", "native", "reduceBool", "reduceNat", "ofReduceBool", "ofReduceNat", "trustCompiler" }
        .ToFrozenSet(StringComparer.Ordinal);

    #endregion
}
