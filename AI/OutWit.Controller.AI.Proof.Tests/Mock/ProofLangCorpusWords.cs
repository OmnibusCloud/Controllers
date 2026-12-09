using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The refused words, each in every place the corpus asks for: as a command behind the
/// declaration, inside a tactic block, behind an unclosed bracket of each kind, behind a comment
/// that ends the line, on the line the declaration ends on; and where it is text and passes: in
/// a comment, a nested comment, a string, a raw string, a name between guillemets, a part of a
/// longer name.
/// <para>
/// The list of the words is written out here and not taken from the package, so that a word
/// dropped from the package's list fails its cases.
/// </para>
/// </summary>
internal static class ProofLangCorpusWords
{
    #region Constants

    /// <summary>Every word a text is refused for by its spelling.</summary>
    public static readonly string[] WORDS =
    [
        "run_cmd", "run_elab", "run_meta", "run_tac", "by_elab", "eval%", "elab", "elab_rules", "macro", "macro_rules", "syntax", "notation", "infix", "infixl", "infixr",
        "prefix", "postfix", "notation3", "initialize", "builtin_initialize", "axiom", "unsafe", "import", "html%", "include_str", "bv_decide", "bv_decide?", "bv_check",
        "idbg", "jsx%", "by_elabq", "run_tacq"
    ];

    private const string TACTICS = "theorem foo (n : Nat) : n + 0 = n := by\n  simp\n  ";
    private const string TERM = "theorem foo (n : Nat) : n + 0 = n := by exact f ";
    private static readonly (string Symbol, string Name)[] BRACKETS = [("(", "round"), ("[", "square"), ("{", "curly"), ("\u27e8", "angle")];

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>Every word in every place.</returns>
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

            yield return Accepted($"{word} in a comment", $"{ProofLangRuns.DECLARATION} -- {word} x");
            yield return Accepted($"{word} in a nested comment", $"{ProofLangRuns.DECLARATION} /- a /- {word} x -/ b -/");
            yield return Accepted($"{word} in a string", $"{TERM}\"{word} x\"");
            yield return Accepted($"{word} in a raw string", $"{TERM}r#\"{word} \" x\"#");
            yield return Accepted($"{word} as a name between guillemets", $"{TERM}\u00ab{word}\u00bb");
            yield return Accepted($"{word} as a part of a longer name", $"{TERM}Foo.{word} x");
        }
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
