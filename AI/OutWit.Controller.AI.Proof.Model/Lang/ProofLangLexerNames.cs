namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The lexer's reading of names and numbers. A name is read whole, with its dots, as Lean reads
/// it (the longest match): <c>Foo.syntax</c> is one name, and <c>syntax</c> behind a blank is a
/// keyword. A number is read by Lean's own rules, and what Lean's reader of numbers refuses is
/// refused here.
/// </summary>
internal static class ProofLangLexerNames
{
    #region Constants

    private const char DOT = '.';
    private const char HASH = '#';
    private const char BACKTICK = '`';
    private const char UNDERSCORE = '_';
    private const char LINE_FEED = '\n';

    /// <summary>The one word behind a hash sign that is no command: the opening of a vector literal, when a bracket follows it directly.</summary>
    private const string VECTOR_LITERAL = "#v[";

    private const string NAME_OPEN = "A name between guillemets is left open.";
    private const string NUMBER_INVALID = "A number is not written as Lean writes one.";
    private const string NUMBER_NAME = "The index of a field is directly followed by a name.";

    #endregion

    #region Functions

    /// <summary>Whether a name starts at a place: a character that starts a part, or an opening guillemet.</summary>
    /// <param name="scan">The reading.</param>
    /// <param name="index">The place.</param>
    /// <returns>True when a name starts there.</returns>
    public static bool StartsName(ProofLangScan scan, int index)
    {
        if (index >= scan.Text.Length)
            return false;

        return scan.Text[index] == ProofLangCharacters.NAME_OPEN || ProofLangCharacters.IsNameStart(ProofLangCharacters.ScalarAt(scan.Text, index, out _));
    }

    /// <summary>
    /// Reads the name that starts at the place reached: parts with dots between them, each plain
    /// or between guillemets.
    /// </summary>
    /// <param name="scan">The reading; it stands on the name's first character.</param>
    public static void ReadName(ProofLangScan scan)
    {
        var start = scan.Position;
        var line = scan.Line;
        if (TryName(scan, start, out var end, out var lines))
        {
            scan.Position = end;
            scan.Add(ProofLangTokenKind.Name, start, line);
            scan.Line += lines;
        }
    }

    /// <summary>
    /// Reads a name behind a backtick: a name as a value, which Lean never reads as a keyword. A
    /// backtick behind another backtick starts none: there Lean reads the name with its parser,
    /// and a keyword stays a keyword.
    /// </summary>
    /// <param name="scan">The reading; it stands on a backtick.</param>
    /// <returns>False when no such name starts here; nothing was read then.</returns>
    public static bool TryReadLiteral(ProofLangScan scan)
    {
        var start = scan.Position;
        if (!StartsName(scan, start + 1) || (start > 0 && scan.Text[start - 1] == BACKTICK))
            return false;

        var line = scan.Line;
        if (TryName(scan, start + 1, out var end, out var lines))
        {
            scan.Position = end;
            scan.Add(ProofLangTokenKind.NameLiteral, start, line);
            scan.Line += lines;
        }

        return true;
    }

    /// <summary>
    /// Reads a word behind a hash sign (<c>#eval</c>): a command by its spelling, whatever the word is.
    /// </summary>
    /// <param name="scan">The reading; it stands on a hash sign.</param>
    /// <returns>False when no word follows the sign directly; nothing was read then.</returns>
    public static bool TryReadHashWord(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        if (start + 1 >= text.Length || !ProofLangCharacters.IsNameStart(ProofLangCharacters.ScalarAt(text, start + 1, out _)))
            return false;

        if (text.AsSpan(start).StartsWith(VECTOR_LITERAL, StringComparison.Ordinal))
            return false;

        var index = start + 1;
        while (index < text.Length && ProofLangCharacters.IsNameRest(ProofLangCharacters.ScalarAt(text, index, out var width)))
            index += width;

        scan.Position = index;
        scan.Add(ProofLangTokenKind.HashWord, start, scan.Line);
        return true;
    }

    /// <summary>
    /// Reads the number that starts at the place reached. Directly behind a dot it is the index
    /// of a field (<c>h.1.le</c>), digits and nothing else; anywhere else it is a literal: decimal
    /// with an optional fraction and exponent, or binary, octal or hexadecimal behind <c>0b</c>,
    /// <c>0o</c>, <c>0x</c>, with underscores between its digits.
    /// <para>
    /// The index of a field is read by Lean's parser, and by its reader of numbers once the
    /// parser has failed: a name directly behind such an index is one thing to the first and
    /// another to the second (<c>h.1e5x</c>), so it is refused.
    /// </para>
    /// </summary>
    /// <param name="scan">The reading; it stands on a digit.</param>
    public static void ReadNumber(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        var index = start;
        var valid = true;

        if (TryReadTag(scan))
            return;

        if (start > 0 && text[start - 1] == DOT)
        {
            while (ProofLangCharacters.IsDigit(scan.At(index)))
                index++;

            if (StartsName(scan, index))
            {
                scan.Fail(start, index - start + 1, scan.Line, NUMBER_NAME);
                return;
            }
        }
        else if (text[start] == '0' && Radix(scan.At(start + 1)) is { } digit)
        {
            index = start + 2;
            valid = TakeDigits(scan, ref index, digit, needDigit: true);
        }
        else
        {
            index = start + 1;
            valid = TakeDigits(scan, ref index, ProofLangCharacters.IsDigit, needDigit: false) && TakeFraction(scan, ref index);
        }

        if (!valid)
        {
            scan.Fail(start, Math.Max(1, index - start), scan.Line, NUMBER_INVALID);
            return;
        }

        scan.Position = index;
        scan.Add(ProofLangTokenKind.Number, start, scan.Line);
    }

    #endregion

    #region Tools

    /// <summary>
    /// Reads the tag of a cross-reference: behind the attribute words <c>stacks</c> and
    /// <c>kerodon</c> Mathlib reads a run of digits and capital letters with a reader of its
    /// own (<c>@[stacks 0BC3]</c>), which Lean's reader of numbers would refuse. Only a run of
    /// digits and capital letters is read so: no keyword of Lean is spelled with them.
    /// </summary>
    private static bool TryReadTag(ProofLangScan scan)
    {
        var text = scan.Text;
        var start = scan.Position;
        if (scan.LastCode() is not { Kind: ProofLangTokenKind.Name } word || !ProofLangWords.TAGGED.GetAlternateLookup<ReadOnlySpan<char>>().Contains(text.AsSpan(word.Offset, word.Length)))
            return false;

        var index = start;
        while (index < text.Length && (ProofLangCharacters.IsDigit(text[index]) || text[index] is >= 'A' and <= 'Z'))
            index++;

        if (index < text.Length && ProofLangCharacters.IsNameRest(ProofLangCharacters.ScalarAt(text, index, out _)))
            return false;

        scan.Position = index;
        scan.Add(ProofLangTokenKind.Tag, start, scan.Line);
        return true;
    }

    /// <summary>
    /// Finds the end of the name that starts at a place.
    /// </summary>
    /// <returns>False when a part between guillemets is left open; the reading is stopped then.</returns>
    private static bool TryName(ProofLangScan scan, int start, out int end, out int lines)
    {
        var text = scan.Text;
        var index = start;
        lines = 0;
        while (true)
        {
            if (text[index] == ProofLangCharacters.NAME_OPEN)
            {
                var close = text.IndexOf(ProofLangCharacters.NAME_CLOSE, index + 1);
                if (close < 0)
                {
                    scan.Fail(index, text.Length - index, scan.Line + lines, NAME_OPEN);
                    end = text.Length;
                    return false;
                }

                lines += text.AsSpan(index, close - index).Count(LINE_FEED);
                index = close + 1;
            }
            else
            {
                ProofLangCharacters.ScalarAt(text, index, out var first);
                index += first;
                while (index < text.Length && ProofLangCharacters.IsNameRest(ProofLangCharacters.ScalarAt(text, index, out var width)))
                    index += width;
            }

            // A dot goes on with the name only when a part follows it directly.
            if (scan.At(index) != DOT || !StartsName(scan, index + 1))
                break;

            index++;
        }

        end = index;
        return true;
    }

    private static Func<int, bool>? Radix(char marker)
    {
        return marker switch
        {
            'b' or 'B' => static scalar => scalar is '0' or '1',
            'o' or 'O' => static scalar => scalar is >= '0' and <= '7',
            'x' or 'X' => ProofLangCharacters.IsHexDigit,
            _ => null
        };
    }

    /// <summary>
    /// Reads digits with underscores between them. An underscore asks for a digit behind it.
    /// </summary>
    /// <returns>False when a digit is missing.</returns>
    private static bool TakeDigits(ProofLangScan scan, ref int index, Func<int, bool> isDigit, bool needDigit)
    {
        while (index < scan.Text.Length)
        {
            var unit = scan.Text[index];
            if (unit == UNDERSCORE)
                needDigit = true;
            else if (isDigit(unit))
                needDigit = false;
            else
                break;

            index++;
        }

        return !needDigit;
    }

    /// <summary>
    /// Reads what may follow the digits of a decimal literal: a dot and a fraction, an exponent.
    /// Two dots end the number (a range). A dot without a digit behind it belongs to the number,
    /// and a name directly behind such a dot is refused, as Lean refuses it.
    /// </summary>
    private static bool TakeFraction(ProofLangScan scan, ref int index)
    {
        var unit = scan.At(index);
        if (unit == DOT && scan.At(index + 1) == DOT)
            return true;

        if (unit is not (DOT or 'e' or 'E'))
            return true;

        var bare = false;
        if (unit == DOT)
        {
            index++;
            if (!ProofLangCharacters.IsDigit(scan.At(index)))
                bare = true;
            else if (!TakeDigits(scan, ref index, ProofLangCharacters.IsDigit, needDigit: false))
                return false;
        }

        if (scan.At(index) is 'e' or 'E')
        {
            var exponent = index + 1;
            if (scan.At(exponent) is '-' or '+')
                exponent++;

            if (!ProofLangCharacters.IsDigit(scan.At(exponent)))
                return false;

            index = exponent;
            return TakeDigits(scan, ref index, ProofLangCharacters.IsDigit, needDigit: false);
        }

        return !bare || !StartsName(scan, index);
    }

    #endregion
}
