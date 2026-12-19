namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The lexer's reading of what stands between quotes: string literals with their escapes and
/// gaps, the text of an interpolated string between its braces, raw strings, and character
/// literals, told apart from an apostrophe that belongs to a notation.
/// </summary>
internal static class ProofLangLexerStrings
{
    #region Constants

    private const char QUOTE = '"';
    private const char APOSTROPHE = '\'';
    private const char ESCAPE = '\\';
    private const char BRACE = '{';
    private const char HASH = '#';
    private const char LINE_FEED = '\n';
    private const char CARRIAGE_RETURN = '\r';
    private const int HEX_ESCAPE_DIGITS = 2;
    private const int UNICODE_ESCAPE_DIGITS = 4;

    /// <summary>The symbols a character literal can stand directly behind: they open a term or part two of them.</summary>
    private const string OPENERS = "([{,\u27e8";

    private const string STRING_OPEN = "A string is left open.";
    private const string RAW_STRING_OPEN = "A raw string is left open.";
    private const string ESCAPE_UNKNOWN = "A string holds an escape Lean does not have.";
    private const string GAP_INVALID = "A string is continued on the next line and holds a second line end in the gap.";
    private const string CHARACTER_OPEN = "A character literal is not closed.";

    #endregion

    #region Functions

    /// <summary>
    /// Reads the string literal that starts at the place reached. A string directly behind
    /// <c>s!</c>, <c>m!</c> or <c>f!</c> is read as an interpolated one: at its first brace the
    /// text stops and code follows, until the brace is closed.
    /// </summary>
    /// <param name="scan">The reading; it stands on the opening quote.</param>
    public static void ReadString(ProofLangScan scan)
    {
        var start = scan.Position;
        var line = scan.Line;
        var interpolated = scan.Tokens.Count > 0
                           && scan.Tokens[^1] is { Kind: ProofLangTokenKind.Name } head
                           && head.End == start
                           && ProofLangWords.INTERPOLATING.GetAlternateLookup<ReadOnlySpan<char>>().Contains(scan.Text.AsSpan(head.Offset, head.Length));

        scan.Position = start + 1;
        ReadText(scan, new ProofLangBrace(start, line, 1), start, line, interpolated, whole: true);
    }

    /// <summary>
    /// Reads on in the text of an interpolated string, behind the brace that closes its code.
    /// </summary>
    /// <param name="scan">The reading; it stands on the closing brace.</param>
    /// <param name="brace">The string the brace belongs to.</param>
    public static void Resume(ProofLangScan scan, ProofLangBrace brace)
    {
        var start = scan.Position;
        var line = scan.Line;
        scan.Position = start + 1;
        ReadText(scan, brace, start, line, interpolated: true, whole: false);
    }

    /// <summary>
    /// Reads a raw string literal (<c>r"..."</c>, <c>r#"..."#</c> with any number of hashes),
    /// which ends at the first quote that the same number of hashes follows.
    /// </summary>
    /// <param name="scan">The reading; it stands on an <c>r</c> where a token starts.</param>
    /// <returns>False when no raw string starts here; nothing was read then.</returns>
    public static bool TryReadRaw(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var index = start + 1;
        while (scan.At(index) == HASH)
            index++;

        if (scan.At(index) != QUOTE)
            return false;

        var hashes = index - start - 1;
        var line = scan.Line;
        for (index++; index < text.Length; index++)
        {
            var unit = text[index];
            if (unit == LINE_FEED)
                scan.Line++;

            if (unit != QUOTE)
                continue;

            var closing = 0;
            while (closing < hashes && scan.At(index + 1 + closing) == HASH)
                closing++;

            if (closing < hashes)
            {
                // Not the end: the hashes read are text, and the character behind them is looked at next.
                index += closing;
                continue;
            }

            scan.Position = index + 1 + hashes;
            scan.Add(ProofLangTokenKind.RawString, start, line);
            return true;
        }

        scan.Fail(start, index - start, line, RAW_STRING_OPEN);
        return true;
    }

    /// <summary>
    /// Reads an apostrophe that stands where a token starts: two of them are a symbol; one
    /// behind a symbol that takes it is part of that notation; anything else is a character
    /// literal as Lean reads one, and a refusal when it is not closed.
    /// </summary>
    /// <param name="scan">The reading; it stands on the apostrophe.</param>
    public static void ReadApostrophe(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var line = scan.Line;
        var behindSymbol = scan.Tokens.Count > 0 && scan.Tokens[^1] is { Kind: ProofLangTokenKind.Symbol } symbol && symbol.End == start;

        if (scan.At(start + 1) == APOSTROPHE)
        {
            scan.Position = start + 2;
            scan.Add(ProofLangTokenKind.Symbol, start, line);
            return;
        }

        var end = CharacterEnd(scan, start, out var lines, out var quoting);
        if (behindSymbol && TakesApostrophe(text.AsSpan(0, start)))
        {
            // The notation's apostrophe. Were it the start of a character literal of a quote, what follows would be a string to one reading and none to the other.
            scan.Position = start + 1;
            scan.Add(ProofLangTokenKind.Symbol, start, line, unsure: end >= 0 && quoting);
            return;
        }

        if (end < 0)
        {
            // Behind a symbol this may be a notation of a library; Lean itself reads a character literal and fails.
            if (!behindSymbol)
            {
                scan.Fail(start, Math.Min(3, text.Length - start), line, CHARACTER_OPEN);
                return;
            }

            scan.Position = start + 1;
            scan.Add(ProofLangTokenKind.Symbol, start, line, unsure: true);
            return;
        }

        scan.Position = end;
        scan.Line += lines;
        scan.Add(ProofLangTokenKind.Character, start, line, unsure: quoting && behindSymbol && !OPENERS.Contains(text[start - 1]));
    }

    #endregion

    #region Tools

    /// <summary>
    /// Reads the text of a string from the place reached to its quote or, in an interpolated
    /// string, to its next brace.
    /// </summary>
    private static void ReadText(ProofLangScan scan, ProofLangBrace literal, int start, int line, bool interpolated, bool whole)
    {
        var text = scan.Text;
        var braced = !whole;
        var index = scan.Position;
        while (index < text.Length)
        {
            var unit = text[index];
            if (unit == QUOTE)
            {
                scan.Position = index + 1;
                scan.Add(whole ? ProofLangTokenKind.String : ProofLangTokenKind.StringPiece, start, line, unsure: braced);
                return;
            }

            if (unit == ESCAPE)
            {
                if (!TryEscape(scan, ref index, inString: true, ref braced))
                    return;

                continue;
            }

            if (unit == BRACE)
            {
                if (interpolated)
                {
                    scan.Position = index + 1;
                    scan.Add(ProofLangTokenKind.StringPiece, start, line, unsure: true);
                    scan.Open(literal);
                    return;
                }

                braced = true;
            }

            if (unit == LINE_FEED)
                scan.Line++;

            index++;
        }

        scan.Fail(literal.Quote, index - literal.Quote, literal.Line, STRING_OPEN);
    }

    /// <summary>
    /// Reads one escape. Lean's escapes are a backslash before a backslash, a quote, an
    /// apostrophe, <c>r</c>, <c>n</c>, <c>t</c>, <c>x</c> and two hexadecimal digits, <c>u</c> and
    /// four; in a string also before a line end (a gap: the line end and the blanks behind it
    /// are no part of the string) and, in an interpolated string, before a brace.
    /// </summary>
    private static bool TryEscape(ProofLangScan scan, ref int index, bool inString, ref bool braced)
    {
        var escaped = scan.At(index + 1);
        switch (escaped)
        {
            case ESCAPE or QUOTE or APOSTROPHE or 'r' or 'n' or 't' when index + 1 < scan.Text.Length:
                index += 2;
                return true;

            case 'x' when HasHex(scan, index + 2, HEX_ESCAPE_DIGITS):
                index += 2 + HEX_ESCAPE_DIGITS;
                return true;

            case 'u' when HasHex(scan, index + 2, UNICODE_ESCAPE_DIGITS):
                index += 2 + UNICODE_ESCAPE_DIGITS;
                return true;

            case BRACE when inString:
                // An escape of an interpolated string only: read as text elsewhere, Lean stops at it.
                braced = true;
                index += 2;
                return true;

            case LINE_FEED when inString:
                return TryGap(scan, ref index, index + 2);

            case CARRIAGE_RETURN when inString && scan.At(index + 2) == LINE_FEED:
                return TryGap(scan, ref index, index + 3);

            default:
                scan.Fail(index, 2, scan.Line, ESCAPE_UNKNOWN);
                return false;
        }
    }

    /// <summary>Reads the blanks behind the line end of a gap: a second line end among them is refused, as Lean refuses it.</summary>
    private static bool TryGap(ProofLangScan scan, ref int index, int behindLineEnd)
    {
        var text = scan.Text;
        var gap = index;
        index = behindLineEnd;
        scan.Line++;
        while (index < text.Length && text[index] is ' ' or '\t' or CARRIAGE_RETURN or LINE_FEED)
        {
            if (text[index] == LINE_FEED)
            {
                scan.Fail(gap, 1, scan.Line - 1, GAP_INVALID);
                return false;
            }

            index++;
        }

        return true;
    }

    private static bool HasHex(ProofLangScan scan, int index, int digits)
    {
        for (var digit = 0; digit < digits; digit++)
        {
            if (!ProofLangCharacters.IsHexDigit(scan.At(index + digit)) || index + digit >= scan.Text.Length)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Where the character literal that starts at an apostrophe ends: one character or one
    /// escape, and the closing apostrophe.
    /// </summary>
    /// <returns>The place behind the closing apostrophe; -1 when this is no character literal.</returns>
    private static int CharacterEnd(ProofLangScan scan, int start, out int lines, out bool quoting)
    {
        var text = scan.Text;
        var index = start + 1;
        lines = 0;
        quoting = false;
        if (index >= text.Length)
            return -1;

        if (text[index] == ESCAPE)
        {
            var escaped = scan.At(index + 1);
            quoting = escaped == QUOTE;
            if (escaped is ESCAPE or QUOTE or APOSTROPHE or 'r' or 'n' or 't' && index + 1 < text.Length)
                index += 2;
            else if (escaped == 'x' && HasHex(scan, index + 2, HEX_ESCAPE_DIGITS))
                index += 2 + HEX_ESCAPE_DIGITS;
            else if (escaped == 'u' && HasHex(scan, index + 2, UNICODE_ESCAPE_DIGITS))
                index += 2 + UNICODE_ESCAPE_DIGITS;
            else
                return -1;
        }
        else
        {
            var scalar = ProofLangCharacters.ScalarAt(text, index, out var width);
            quoting = scalar is QUOTE or ProofLangCharacters.NAME_OPEN or BRACE or '}';
            lines = scalar == LINE_FEED ? 1 : 0;
            index += width;
        }

        return scan.At(index) == APOSTROPHE && index < text.Length ? index + 1 : -1;
    }

    private static bool TakesApostrophe(ReadOnlySpan<char> before)
    {
        foreach (var symbol in ProofLangWords.APOSTROPHE_BEHIND)
        {
            if (before.EndsWith(symbol, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    #endregion
}
