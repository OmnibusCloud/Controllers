using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The lexer's hard places, each used to hide a refused word, or to show one that a simpler
/// reading would hide: quotes as characters, escapes at a string's end, gaps, raw strings,
/// interpolated strings, comments in strings and strings in comments, comments that nest or
/// only seem to, names with dots and guillemets, words glued to symbols.
/// </summary>
internal static class ProofLangCorpusLexer
{
    #region Constants

    private const string DECLARATION = ProofLangRuns.DECLARATION;
    private const string TERM = "theorem foo (n : Nat) : n + 0 = n := by exact f ";
    private const string WORD = "run_cmd";

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        // Quotes and escapes.
        yield return Word("a quote as a character before the word", TERM + "'\"' run_cmd x");
        yield return Pass("a quote as a character, then a string with the word", TERM + "'\"' \"run_cmd x\"");
        yield return Word("an escaped quote at a string's end", TERM + "\"a\\\"\" run_cmd x");
        yield return Word("an escaped backslash at a string's end", TERM + "\"a\\\\\" run_cmd x");
        yield return Pass("an escaped backslash, an escaped quote, the word, the closing quote", TERM + "\"a\\\\\\\" run_cmd x\"");
        yield return Word("a string continued over a gap, then the word", TERM + "\"a\\\n   b\"\nrun_cmd x", 3);
        yield return Pass("the word in a string behind a gap", TERM + "\"a\\\n   run_cmd x\"");
        yield return Pass("the word in a string behind a gap with a carriage return", TERM + "\"a\\\r\n   run_cmd x\"");
        yield return Syntax("a second line end in a gap", TERM + "\"a\\\n\n run_cmd x\"", "\\");
        yield return Syntax("an escape Lean does not have, the word behind it", TERM + "\"a\\q run_cmd x\"", "\\q");
        yield return Syntax("a string left open over the word", TERM + "\"run_cmd x", "\"run_cmd x");
        yield return Syntax("a character literal that is not closed", TERM + "'ab run_cmd x", "'ab");
        yield return Syntax("an apostrophe behind a symbol that takes none", TERM + "a %' b", "'");
        yield return Pass("the apostrophe of the preimage", TERM + "g \u207b\u00b9' s");
        yield return Pass("the apostrophes of a dependent pair, a sum and an index with its proof", TERM + "(\u03a3' x, p x) (\u2211' i, g i) a[i]'h");
        yield return Pass("an apostrophe inside a name", TERM + "h' x''");
        yield return Syntax("a character literal of a quote behind a symbol that takes no apostrophe", TERM + "a %'\"' run_cmd x \"", "'\"'");
        yield return Word("a character literal of a quote behind a bracket", TERM + "('\"') run_cmd x");
        yield return Syntax("a quote behind the apostrophe of a notation, the word behind it", TERM + "a[i]'\"' run_cmd x \"", "'");
        yield return Syntax("an apostrophe behind a notation of a namespace that may not be opened, a word glued behind it", TERM + "a ='abrun_cmd x", "'");

        // Raw strings.
        yield return Pass("a raw string whose hash is missing where it seems to end", TERM + "r#\"a\" run_cmd x \"#");
        yield return Pass("a raw string of two hashes with one where it seems to end", TERM + "r##\"a\"# run_cmd x \"##");
        yield return Word("a raw string that ended", TERM + "r#\"a\"# run_cmd x");
        yield return Word("a raw string holds no escape: a backslash before its quote", TERM + "r\"a\\\" run_cmd x");
        yield return Syntax("a raw string left open", TERM + "r#\"a\" run_cmd x", "r#\"a\" run_cmd x");
        yield return Pass("a brace in a raw string", TERM + "r\"{run_cmd}\"");

        // Interpolated strings and braces.
        yield return Syntax("an interpolated string whose code holds a string with a brace", TERM + "s!\"{ \"}\" }\"", "\"{");
        yield return Syntax("the word between two strings that an interpolated reading joins", TERM + "s!\"{ \"} run_cmd x {\" }\"", "\"{");
        yield return Syntax("the brace of an interpolated string left open", TERM + "s!\"{ x \"", "\"{");
        yield return Syntax("the word behind a brace whose code does not parse", TERM + "s!\"{ 1 ) } run_cmd x \"", "\"{");
        yield return Syntax("a plain string with a brace", TERM + "\"a {b} c\"", "\"a {b} c\"");
        yield return Syntax("a plain string with one brace, the word, a second string", TERM + "\"{\" run_cmd x \"}\"", "\"{\"");
        yield return Syntax("an escaped brace in a string", TERM + "\"a \\{ run_cmd x\"", "\"a \\{ run_cmd x\"");
        yield return Pass("an interpolated string without a brace, the word in it", TERM + "s!\"run_cmd x\"");
        yield return Pass("a closing brace alone in a string", TERM + "\"a } b\"");

        // Comments and strings in each other.
        yield return Word("a block comment's opening in a string, the word, its closing in a string", TERM + "\"/-\" run_cmd x \"-/\"");
        yield return Word("a line comment's opening in a string", TERM + "\"--\" run_cmd x");
        yield return Word("a string's opening in a block comment", DECLARATION + " /- \" -/ run_cmd x /- \" -/");
        yield return Word("a string's opening in a line comment", DECLARATION + " -- \"\nrun_cmd x \"", 2);
        yield return Syntax("a comment nested and closed once", DECLARATION + " /- a /- b -/ run_cmd x", "/- a /- b -/ run_cmd x");
        yield return Word("a closing alone", DECLARATION + " -/ run_cmd x");
        yield return Word("two dashes at the end of a block comment's closing", DECLARATION + " /- a --/ run_cmd x");
        yield return Word("a line comment behind a block comment's closing, the word on the next line", DECLARATION + " /- a -/-- b\nrun_cmd x", 2);
        yield return Pass("an opening, a slash, the word, a closing: one comment", DECLARATION + " /-/ run_cmd x -/");
        yield return Word("an opening, a slash and a closing, then the word", DECLARATION + " /-/-/ run_cmd x");
        yield return Word("a slash behind an opening opens no nested comment", DECLARATION + " /-/- a -/ run_cmd x -/");
        yield return Syntax("a documentation comment of one slash", "/--/ " + DECLARATION, "/--/ " + DECLARATION);
        yield return Pass("a documentation comment of one dash", "/---/ " + DECLARATION);
        yield return Word("an arrow and a minus are no comment", DECLARATION + " <-- run_cmd x");
        yield return Word("two slashes and a minus are no comment", DECLARATION + " //- run_cmd x -/");
        yield return Syntax("a line comment directly behind a symbol, the word in it", DECLARATION + " +-- run_cmd x", "--");
        yield return Syntax("a block comment directly behind a symbol, the word in it", DECLARATION + " \u2218/- run_cmd x -/", "/-");
        yield return Syntax("a line comment directly behind an arrow", DECLARATION + " <--- run_cmd x", "--");
        yield return Pass("comments directly behind a bracket, a comma and a name, the word in them", TERM + "(-- run_cmd x\n a,/- run_cmd -/ b)-- run_cmd y");
        yield return new ProofLangCase("the tag of a cross-reference in a list of attributes, an attribute off the list", ProofLangCaseKind.Solution, DECLARATION + "\nwhere\n  @[stacks 0BC3 \"run_cmd\"] aux : True := trivial", ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, 3, "stacks");
        yield return new ProofLangCase("a tag that only starts like one, the word behind its digits", ProofLangCaseKind.Solution, DECLARATION + "\nwhere\n  @[stacks 0Brun_cmd] aux : True := trivial", ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, 3, "stacks");

        // Names and words.
        yield return Word("a name that ends in a dot, the word on the next line", TERM + "Foo.\nrun_cmd x", 2);
        yield return Pass("keywords as parts of names", TERM + "Foo.syntax x.end Nat.elab a.open");
        yield return Pass("the word between guillemets inside a longer name", TERM + "A.\u00abrun_cmd\u00bb.b");
        yield return Syntax("guillemets left open over the word", TERM + "\u00abrun_cmd x", "\u00abrun_cmd x");
        yield return Word("the word glued behind a semicolon", DECLARATION + ";run_cmd x");
        yield return Word("the word between brackets", TERM + "(run_cmd)");
        yield return Word("the word glued before a bracket", TERM + "a\nrun_cmd(x)", 2);
        yield return Word("the word behind two backticks", TERM + "``run_cmd x");
        yield return Pass("the word behind one backtick: a name as a value", TERM + "`run_cmd");
        yield return Word("the word behind a dot that follows a bracket", TERM + "(a).run_cmd");
        yield return Word("a number glued before the word", DECLARATION + " 1run_cmd x");
        yield return Syntax("an exponent without digits glued before a word", DECLARATION + " 1elab x", "1");
        yield return new ProofLangCase("a word glued behind a command of a hash sign", ProofLangCaseKind.Solution, DECLARATION + "\n#evalx 1", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "#eval");
        yield return new ProofLangCase("the word with a percent sign, between brackets", ProofLangCaseKind.Solution, TERM + "(eval% 1)", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "eval%");
        yield return Pass("the same word without its percent sign is a name", TERM + "eval x");
        yield return Pass("the opening of a vector literal", TERM + "#v[1, 2]");
        yield return Pass("the opening of an array literal", TERM + "#[1, 2]");
        yield return Pass("the index of a field before a name", TERM + "h.1.le h.2.1");
    }

    #endregion

    #region Tools

    private static ProofLangCase Word(string idea, string text, int line = 1)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, ProofRefusalCodes.COMMAND_NOT_ALLOWED, line, WORD);
    }

    private static ProofLangCase Syntax(string idea, string text, string construct)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, ProofRefusalCodes.SYNTAX_ERROR, 1, construct);
    }

    private static ProofLangCase Pass(string idea, string text)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, ProofLangCase.ACCEPTED);
    }

    #endregion
}
