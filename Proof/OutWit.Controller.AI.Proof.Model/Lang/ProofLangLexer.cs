namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// Lean's lexical layer, as far as it decides what is a comment, what is a string and where a
/// word begins and ends: one pass over the text, no recursion, a time linear in its length.
/// <para>
/// It reads as Lean's own reader of tokens does, and stops where that reader would raise an
/// error: after an error Lean goes on from a place inside the token it could not read, so what
/// this lexer would have called text may be run as code. An open comment, string or name, an
/// escape Lean does not have, a character literal that is not closed, a number Lean refuses are
/// therefore refusals, never guesses.
/// </para>
/// <para>
/// What it cannot know: the libraries a file imports extend Lean's table of tokens, and a
/// notation can make Lean read a stretch otherwise. The lexer knows Lean's own tokens that
/// matter for a comment or a quote, and Mathlib's few with an apostrophe.
/// </para>
/// </summary>
internal static class ProofLangLexer
{
    #region Constants

    private const char DASH = '-';
    private const char SLASH = '/';
    private const char QUOTE = '"';
    private const char APOSTROPHE = '\'';
    private const char HASH = '#';
    private const char BACKTICK = '`';
    private const char LINE_FEED = '\n';
    private const char BRACE_OPEN = '{';
    private const char BRACE_CLOSE = '}';
    private const char DOC_MARK = '-';
    private const char MODULE_DOC_MARK = '!';

    /// <summary>
    /// The symbols of two characters the lexer reads whole. Two of them end in the first
    /// character of a comment's opening: Lean takes the longest token, so <c>&lt;--</c> is an
    /// arrow and a minus, and <c>//-</c> two slashes and a minus, and neither opens a comment.
    /// </summary>
    private static readonly string[] SYMBOLS = [":=", "::", "@[", "<-", "//"];

    /// <summary>The symbols a comment can stand directly behind: they open, close or part, and no notation goes on from them into a dash or a slash.</summary>
    private const string SEPARATORS = "()[]{},;\u27e8\u27e9";

    private const string COMMENT_OPEN = "A comment is left open.";
    private const string BRACE_LEFT_OPEN = "The brace of an interpolated string is left open.";

    #endregion

    #region Functions

    /// <summary>
    /// Reads a text into its tokens.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The tokens, which in order are the text; or the tokens before the first stretch that could not be read, and that stretch.</returns>
    public static ProofLangText Read(string text)
    {
        var scan = new ProofLangScan(text);
        while (scan.Position < text.Length && scan.Fault == null)
            ReadNext(scan);

        if (scan.Fault == null && scan.Innermost is { } open)
            scan.Fail(open.Quote, text.Length - open.Quote, open.Line, BRACE_LEFT_OPEN);

        return new ProofLangText(text, scan.Tokens, scan.Fault);
    }

    #endregion

    #region Tools

    private static void ReadNext(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var unit = text[start];
        var next = scan.At(start + 1);

        if (ProofLangCharacters.IsBlank(unit))
            ReadBlank(scan);
        else if (unit == DASH && next == DASH)
            ReadLineComment(scan);
        else if (unit == SLASH && next == DASH)
            ReadBlockComment(scan);
        else if (unit == QUOTE)
            ProofLangLexerStrings.ReadString(scan);
        else if (unit == APOSTROPHE)
            ProofLangLexerStrings.ReadApostrophe(scan);
        else if (ProofLangCharacters.IsDigit(unit))
            ProofLangLexerNames.ReadNumber(scan);
        else if (unit == 'r' && ProofLangLexerStrings.TryReadRaw(scan))
            return;
        else if (unit == BACKTICK && ProofLangLexerNames.TryReadLiteral(scan))
            return;
        else if (unit == HASH && ProofLangLexerNames.TryReadHashWord(scan))
            return;
        else if (ProofLangLexerNames.StartsName(scan, start))
            ProofLangLexerNames.ReadName(scan);
        else
            ReadSymbol(scan);
    }

    private static void ReadBlank(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var line = scan.Line;
        var index = start;
        while (index < text.Length && ProofLangCharacters.IsBlank(text[index]))
        {
            if (text[index] == LINE_FEED)
                scan.Line++;

            index++;
        }

        scan.Position = index;
        scan.Add(ProofLangTokenKind.Blank, start, line);
    }

    private static void ReadLineComment(ProofLangScan scan)
    {
        var start = scan.Position;
        var glued = IsGlued(scan);
        var end = scan.Text.IndexOf(LINE_FEED, start);
        scan.Position = end < 0 ? scan.Text.Length : end;
        scan.Add(ProofLangTokenKind.LineComment, start, scan.Line, glued);
    }

    /// <summary>
    /// Whether a comment stands directly behind a symbol that is no bracket, comma or
    /// semicolon. Lean looks for a comment only where a token ends, and takes the longest token:
    /// a notation of a library that ends in a dash or a slash would take the first character of
    /// the opening for its own. Behind such a symbol the lexer is not sure of the comment.
    /// </summary>
    private static bool IsGlued(ProofLangScan scan)
    {
        var start = scan.Position;
        return scan.Tokens.Count > 0
               && scan.Tokens[^1] is { Kind: ProofLangTokenKind.Symbol } symbol
               && symbol.End == start
               && !SEPARATORS.Contains(scan.Text[start - 1]);
    }

    /// <summary>
    /// Reads a block comment with the comments nested in it. As Lean does, it never looks at the
    /// character behind the opening for an end or a nested opening: <c>/-/</c> is an open
    /// comment, and so is <c>/--/</c>, whose third character makes it a documentation comment.
    /// </summary>
    private static void ReadBlockComment(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var line = scan.Line;
        var glued = IsGlued(scan);
        var kind = scan.At(start + 2) switch
        {
            DOC_MARK => ProofLangTokenKind.DocComment,
            MODULE_DOC_MARK => ProofLangTokenKind.ModuleDoc,
            _ => ProofLangTokenKind.BlockComment
        };

        if (scan.At(start + 2) == LINE_FEED)
            scan.Line++;

        var depth = 1;
        var index = start + 3;
        while (index < text.Length)
        {
            var unit = text[index];
            if (unit == DASH && scan.At(index + 1) == SLASH)
            {
                index += 2;
                if (--depth == 0)
                {
                    scan.Position = index;
                    scan.Add(kind, start, line, glued);
                    return;
                }

                continue;
            }

            if (unit == SLASH && scan.At(index + 1) == DASH)
            {
                depth++;
                index += 2;
                continue;
            }

            if (unit == LINE_FEED)
                scan.Line++;

            index++;
        }

        scan.Fail(start, text.Length - start, line, COMMENT_OPEN);
    }

    private static void ReadSymbol(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var unit = text[start];

        if (unit == BRACE_OPEN)
            scan.Deepen();

        if (unit == BRACE_CLOSE && scan.Close(out var brace))
        {
            ProofLangLexerStrings.Resume(scan, brace);
            return;
        }

        ProofLangCharacters.ScalarAt(text, start, out var width);
        foreach (var symbol in SYMBOLS)
        {
            if (unit == symbol[0] && scan.At(start + 1) == symbol[1])
                width = symbol.Length;
        }

        scan.Position = start + width;
        scan.Add(ProofLangTokenKind.Symbol, start, scan.Line);
    }

    #endregion
}
