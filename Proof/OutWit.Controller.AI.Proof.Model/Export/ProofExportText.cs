using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// What the pre-check does with the text of an export: what a refusal may show of it, and the
/// reading of a JSON string that is written with escapes.
/// </summary>
internal static class ProofExportText
{
    #region Constants

    /// <summary>The most characters of a token a refusal shows.</summary>
    public const int TOKEN_CHARACTERS = 64;

    private const string CUT_MARK = "...";
    private const char BLANK = ' ';
    private const byte ESCAPE = (byte)'\\';
    private const int ESCAPED_UNIT_BYTES = 6;

    #endregion

    #region Functions

    /// <summary>
    /// What a refusal shows of a token of the export: the token when it is short, its start and a
    /// mark when it is long, on one plain line. A blank stands in place of every control
    /// character, every line and paragraph separator, every character that turns the direction
    /// of a text or cannot be seen, and every byte that is no UTF-8. The characters blanked are
    /// a fixed list, not a table of the runtime, so that the same token reads the same on every
    /// machine.
    /// </summary>
    /// <param name="utf8">The token's bytes.</param>
    /// <returns>At most <see cref="TOKEN_CHARACTERS"/> characters.</returns>
    public static string Token(ReadOnlySpan<byte> utf8)
    {
        Span<char> shown = stackalloc char[TOKEN_CHARACTERS];
        var length = 0;
        var cut = false;

        while (!utf8.IsEmpty)
        {
            Rune.DecodeFromUtf8(utf8, out var rune, out var consumed);
            utf8 = utf8[consumed..];
            if (!Append(shown, ref length, rune))
            {
                cut = true;
                break;
            }
        }

        return Finish(shown, length, cut);
    }

    /// <summary>
    /// What a refusal shows of a token that is a text already: the same rules as for bytes, with
    /// a blank for every half of a surrogate pair that stands alone.
    /// </summary>
    /// <param name="text">The token.</param>
    /// <returns>At most <see cref="TOKEN_CHARACTERS"/> characters.</returns>
    public static string Token(string text)
    {
        Span<char> shown = stackalloc char[TOKEN_CHARACTERS];
        var length = 0;
        var cut = false;

        foreach (var rune in text.EnumerateRunes())
        {
            if (!Append(shown, ref length, rune))
            {
                cut = true;
                break;
            }
        }

        return Finish(shown, length, cut);
    }

    /// <summary>
    /// Reads the content of a JSON string that is written with escapes. The reader of the line
    /// has held every escape to the grammar already; what is left to refuse is half of a
    /// surrogate pair that stands alone, which is no character.
    /// </summary>
    /// <param name="raw">The string's bytes between its quotes.</param>
    /// <param name="target">Where the text goes: at least as long as <paramref name="raw"/>, since no escape reads longer than it is written.</param>
    /// <param name="written">The bytes written.</param>
    /// <returns>False when the string holds half of a surrogate pair alone.</returns>
    public static bool TryUnescape(ReadOnlySpan<byte> raw, Span<byte> target, out int written)
    {
        written = 0;
        while (!raw.IsEmpty)
        {
            var plain = raw.IndexOf(ESCAPE);
            if (plain < 0)
                plain = raw.Length;

            raw[..plain].CopyTo(target[written..]);
            written += plain;
            raw = raw[plain..];
            if (raw.IsEmpty)
                break;

            if (raw.Length < 2)
                return false;

            if (raw[1] != (byte)'u')
            {
                if (!TrySimple(raw[1], out var simple))
                    return false;

                target[written++] = simple;
                raw = raw[2..];
                continue;
            }

            if (!TryUnit(raw, out var first))
                return false;

            raw = raw[ESCAPED_UNIT_BYTES..];
            var scalar = (int)first;
            if (char.IsLowSurrogate((char)first))
                return false;

            if (char.IsHighSurrogate((char)first))
            {
                if (raw.Length < 2 || raw[0] != ESCAPE || raw[1] != (byte)'u' || !TryUnit(raw, out var second) || !char.IsLowSurrogate((char)second))
                    return false;

                raw = raw[ESCAPED_UNIT_BYTES..];
                scalar = char.ConvertToUtf32((char)first, (char)second);
            }

            written += new Rune(scalar).EncodeToUtf8(target[written..]);
        }

        return true;
    }

    #endregion

    #region Tools

    private static bool Append(Span<char> shown, ref int length, Rune rune)
    {
        var shownRune = IsHidden(rune.Value) ? new Rune(BLANK) : rune;
        if (length + shownRune.Utf16SequenceLength > shown.Length)
            return false;

        length += shownRune.EncodeToUtf16(shown[length..]);
        return true;
    }

    private static string Finish(Span<char> shown, int length, bool cut)
    {
        if (!cut)
            return new string(shown[..length]);

        var kept = Math.Min(length, TOKEN_CHARACTERS - CUT_MARK.Length);
        if (kept > 0 && char.IsHighSurrogate(shown[kept - 1]))
            kept--;

        return string.Concat(shown[..kept], CUT_MARK);
    }

    /// <summary>
    /// Whether a character is shown as a blank: the controls of ASCII and of Latin-1, the soft
    /// hyphen, the marks that turn or hide text (U+061C, U+180E, U+200B to U+200F, U+2028 to
    /// U+202F, U+2060 to U+206F, U+FEFF), the spaces other than the plain one (U+00A0, U+1680,
    /// U+2000 to U+200A, U+202F, U+205F, U+3000), the replacement character and its neighbours
    /// (U+FFF0 to U+FFFF) and the tag characters (U+E0000 to U+E007F).
    /// </summary>
    internal static bool IsHidden(int scalar)
    {
        return scalar < 0x20
               || scalar is >= 0x7F and <= 0xA0
               || scalar == 0xAD
               || scalar == 0x061C
               || scalar == 0x1680
               || scalar == 0x180E
               || scalar is >= 0x2000 and <= 0x200F
               || scalar is >= 0x2028 and <= 0x202F
               || scalar is >= 0x205F and <= 0x206F
               || scalar == 0x3000
               || scalar == 0xFEFF
               || scalar is >= 0xFFF0 and <= 0xFFFF
               || scalar is >= 0xE0000 and <= 0xE007F;
    }

    /// <summary>The character a two-character escape stands for.</summary>
    /// <param name="escaped">The character behind the backslash.</param>
    /// <param name="value">The character it stands for.</param>
    /// <returns>False when JSON has no such escape.</returns>
    internal static bool TrySimple(byte escaped, out byte value)
    {
        value = escaped switch
        {
            (byte)'"' => (byte)'"',
            (byte)'\\' => (byte)'\\',
            (byte)'/' => (byte)'/',
            (byte)'b' => 0x08,
            (byte)'f' => 0x0C,
            (byte)'n' => 0x0A,
            (byte)'r' => 0x0D,
            (byte)'t' => 0x09,
            _ => 0
        };

        return value != 0;
    }

    /// <summary>Reads the four hexadecimal digits of an escape that starts at the backslash.</summary>
    /// <param name="escape">The text from the backslash on.</param>
    /// <param name="unit">The unit of UTF-16 they name.</param>
    /// <returns>False when four digits do not stand there.</returns>
    internal static bool TryUnit(ReadOnlySpan<byte> escape, out ushort unit)
    {
        unit = 0;
        if (escape.Length < ESCAPED_UNIT_BYTES)
            return false;

        var value = 0;
        for (var index = 2; index < ESCAPED_UNIT_BYTES; index++)
        {
            var digit = HexValue(escape[index]);
            if (digit < 0)
                return false;

            value = (value << 4) | digit;
        }

        unit = (ushort)value;
        return true;
    }

    private static int HexValue(byte character)
    {
        return character switch
        {
            >= (byte)'0' and <= (byte)'9' => character - '0',
            >= (byte)'a' and <= (byte)'f' => character - 'a' + 10,
            >= (byte)'A' and <= (byte)'F' => character - 'A' + 10,
            _ => -1
        };
    }

    #endregion
}
