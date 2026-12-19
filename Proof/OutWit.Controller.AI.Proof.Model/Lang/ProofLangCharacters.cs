using System.Buffers;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The characters of a Lean text: which of them make a name (Lean's own classes, as fixed
/// ranges, so that every machine reads a name the same way), which are blanks, and which a text
/// may not hold at all.
/// </summary>
internal static class ProofLangCharacters
{
    #region Constants

    /// <summary>The character that opens a name written between guillemets.</summary>
    public const char NAME_OPEN = (char)0xAB;

    /// <summary>The character that closes a name written between guillemets.</summary>
    public const char NAME_CLOSE = (char)0xBB;

    private const char LINE_FEED = '\n';
    private const char CARRIAGE_RETURN = '\r';

    #endregion

    #region Functions

    /// <summary>
    /// The character at a place of a text, a surrogate pair read as one.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The place.</param>
    /// <param name="width">How many units of the text the character takes: 1 or 2.</param>
    /// <returns>The character's scalar; half of a pair that stands alone is returned as it is.</returns>
    public static int ScalarAt(string text, int index, out int width)
    {
        var unit = text[index];
        if (char.IsHighSurrogate(unit) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
        {
            width = 2;
            return char.ConvertToUtf32(unit, text[index + 1]);
        }

        width = 1;
        return unit;
    }

    /// <summary>Whether a character is a blank between tokens: a space, a line feed, a carriage return, a tab.</summary>
    /// <param name="unit">The character.</param>
    /// <returns>True for a blank.</returns>
    public static bool IsBlank(char unit)
    {
        return unit is ' ' or LINE_FEED or CARRIAGE_RETURN or '\t';
    }

    /// <summary>Whether a character is a decimal digit of ASCII.</summary>
    /// <param name="scalar">The character.</param>
    /// <returns>True for 0 to 9.</returns>
    public static bool IsDigit(int scalar)
    {
        return scalar is >= '0' and <= '9';
    }

    /// <summary>Whether a character is a hexadecimal digit.</summary>
    /// <param name="scalar">The character.</param>
    /// <returns>True for 0 to 9, a to f and A to F.</returns>
    public static bool IsHexDigit(int scalar)
    {
        return IsDigit(scalar) || scalar is >= 'a' and <= 'f' || scalar is >= 'A' and <= 'F';
    }

    /// <summary>Whether a character can start a part of a name: a letter of ASCII, an underscore, or a letter-like character.</summary>
    /// <param name="scalar">The character.</param>
    /// <returns>True when a name's part can start with it.</returns>
    public static bool IsNameStart(int scalar)
    {
        return IsLetter(scalar) || scalar == '_' || IsLetterLike(scalar);
    }

    /// <summary>
    /// Whether a character can stand inside a part of a name: what can start one, a digit, an
    /// apostrophe, an exclamation mark, a question mark, or a subscript.
    /// </summary>
    /// <param name="scalar">The character.</param>
    /// <returns>True when a name's part can go on with it.</returns>
    public static bool IsNameRest(int scalar)
    {
        return IsLetter(scalar) || IsDigit(scalar) || scalar is '_' or '\'' or '!' or '?' || IsLetterLike(scalar) || IsSubscript(scalar);
    }

    /// <summary>
    /// The first character of a text that a text may not hold, by the list a refusal blanks in
    /// what it shows: a control character other than a line feed and a carriage return directly
    /// before one, a byte order mark, a line or paragraph separator, a character that turns the
    /// direction of text or cannot be seen, and half of a surrogate pair that stands alone.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The line of that character (the first line is 1); 0 when there is none.</param>
    /// <returns>The place of the character; -1 when the text holds none.</returns>
    public static int FirstRefused(string text, out int line)
    {
        line = 1;
        for (var index = 0; index < text.Length; index++)
        {
            var unit = text[index];
            if (unit == LINE_FEED)
            {
                line++;
                continue;
            }

            // Plain ASCII, which is nearly all of a Lean text, needs no look at the list.
            if (unit is >= ' ' and < (char)0x7F)
                continue;

            if (unit == CARRIAGE_RETURN && index + 1 < text.Length && text[index + 1] == LINE_FEED)
                continue;

            var scalar = ScalarAt(text, index, out var width);
            if (char.IsSurrogate(unit) && width == 1)
                return index;

            if (ProofExportText.IsHidden(scalar))
                return index;

            index += width - 1;
        }

        line = 0;
        return -1;
    }

    /// <summary>
    /// The first byte of a text that is no UTF-8.
    /// </summary>
    /// <param name="utf8">The text's bytes.</param>
    /// <param name="line">The line of that byte (the first line is 1); 0 when every byte is UTF-8.</param>
    /// <returns>The place of the byte; -1 when the bytes are UTF-8.</returns>
    public static int FirstInvalid(ReadOnlySpan<byte> utf8, out int line)
    {
        line = 0;
        var rest = utf8;
        while (!rest.IsEmpty)
        {
            if (Rune.DecodeFromUtf8(rest, out _, out var consumed) != OperationStatus.Done)
            {
                var place = utf8.Length - rest.Length;
                line = 1 + utf8[..place].Count((byte)LINE_FEED);
                return place;
            }

            rest = rest[consumed..];
        }

        return -1;
    }

    #endregion

    #region Tools

    private static bool IsLetter(int scalar)
    {
        return scalar is >= 'a' and <= 'z' || scalar is >= 'A' and <= 'Z';
    }

    /// <summary>
    /// Lean's letter-like characters: Greek but lambda, capital pi and capital sigma; Coptic;
    /// polytonic Greek; the letter-like block; the mathematical alphabets; the letters of
    /// Latin-1 and of Latin Extended-A.
    /// </summary>
    private static bool IsLetterLike(int scalar)
    {
        if (scalar < 0xC0)
            return false;

        return scalar is >= 0x3B1 and <= 0x3C9 && scalar != 0x3BB
               || scalar is >= 0x391 and <= 0x3A9 && scalar != 0x3A0 && scalar != 0x3A3
               || scalar is >= 0x3CA and <= 0x3FB
               || scalar is >= 0x1F00 and <= 0x1FFE
               || scalar is >= 0x2100 and <= 0x214F
               || scalar is >= 0x1D49C and <= 0x1D59F
               || scalar is >= 0xC0 and <= 0xFF && scalar != 0xD7 && scalar != 0xF7
               || scalar is >= 0x100 and <= 0x17F;
    }

    /// <summary>Lean's subscripts: the digits, the small letters of two blocks, and one more.</summary>
    private static bool IsSubscript(int scalar)
    {
        return scalar is >= 0x2080 and <= 0x2089
               || scalar is >= 0x2090 and <= 0x209C
               || scalar is >= 0x1D62 and <= 0x1D6A
               || scalar == 0x2C7C;
    }

    #endregion
}
