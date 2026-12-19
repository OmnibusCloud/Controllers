using System.Buffers;
using System.Text;
using System.Text.Unicode;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// Makes texts of the JSON strings of an item: the words, the id and the tags strictly, and the Lean
/// texts as the language layer takes them. A Lean text keeps half of a surrogate pair an escape wrote
/// alone, so that the layer refuses the character by its place, as it does in any other text; and a
/// text longer than its kind may be is made only as far as the layer needs to see that it is.
/// </summary>
internal static class ProofItemSetText
{
    #region Constants

    /// <summary>The most bytes of JSON one unit of UTF-16 takes: an escape of four hexadecimal digits.</summary>
    public const int ESCAPE_BYTES = 6;

    private const byte ESCAPE = (byte)'\\';
    private const byte UNICODE = (byte)'u';

    #endregion

    #region Functions

    /// <summary>Whether a JSON string is a word.</summary>
    /// <param name="raw">The string between its quotes, as the line writes it.</param>
    /// <param name="word">The word, in ASCII.</param>
    /// <returns>True when the string, its escapes read, is the word.</returns>
    public static bool Is(ReadOnlySpan<byte> raw, ReadOnlySpan<byte> word)
    {
        if (raw.IndexOf(ESCAPE) < 0)
            return raw.SequenceEqual(word);

        if (raw.Length > word.Length * ESCAPE_BYTES)
            return false;

        Span<byte> text = stackalloc byte[raw.Length];
        return ProofExportText.TryUnescape(raw, text, out var length) && text[..length].SequenceEqual(word);
    }

    /// <summary>The text of a JSON string that must be valid Unicode and short.</summary>
    /// <param name="raw">The string between its quotes, as the line writes it.</param>
    /// <param name="most">The most characters (code points) the text may have.</param>
    /// <returns>The text; null when it is longer, or holds half of a surrogate pair alone.</returns>
    public static string? Short(ReadOnlySpan<byte> raw, int most)
    {
        // A code point is at most two units of UTF-16, each an escape.
        if (raw.Length > most * 2 * ESCAPE_BYTES)
            return null;

        var bytes = new byte[raw.Length];
        if (!ProofExportText.TryUnescape(raw, bytes, out var length))
            return null;

        var text = Encoding.UTF8.GetString(bytes, 0, length);
        return Characters(text) <= most ? text : null;
    }

    /// <summary>The characters of a text, as a schema's <c>maxLength</c> counts them: code points, not units of UTF-16.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The number of code points.</returns>
    public static int Characters(string text)
    {
        var count = 0;
        foreach (var _ in text.EnumerateRunes())
            count++;

        return count;
    }

    /// <summary>
    /// The text of a JSON string that is Lean: whole when it has at most so many units of UTF-16, and
    /// cut a unit or two behind that otherwise. A text of more units than its kind has bytes is too long
    /// whatever follows, so the layer's answer to the cut text is its answer to the whole one.
    /// </summary>
    /// <param name="raw">The string between its quotes, as the line writes it: valid UTF-8 with the escapes of JSON.</param>
    /// <param name="most">The most bytes of UTF-8 a text of its kind may have.</param>
    /// <returns>The text; half of a surrogate pair an escape wrote alone stands in it as it came.</returns>
    public static string Lean(ReadOnlySpan<byte> raw, int most)
    {
        // No byte of the string makes more than one unit of UTF-16, and there is always room for two
        // units more while the text is not past its bound: every step of the loop gets on.
        var buffer = ArrayPool<char>.Shared.Rent(Math.Min(raw.Length, most + 2));
        try
        {
            var written = 0;
            while (!raw.IsEmpty && written <= most)
            {
                var plain = raw.IndexOf(ESCAPE);
                if (plain < 0)
                    plain = raw.Length;

                if (plain > 0)
                {
                    Utf8.ToUtf16(raw[..plain], buffer.AsSpan(written, Math.Min(buffer.Length, most + 2) - written), out var used, out var units);
                    raw = raw[used..];
                    written += units;
                    continue;
                }

                buffer[written++] = Escaped(raw, out var length);
                raw = raw[length..];
            }

            return new string(buffer, 0, written);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    #endregion

    #region Tools

    /// <summary>The unit one escape stands for. The reader of the line has held it to the grammar.</summary>
    private static char Escaped(ReadOnlySpan<byte> escape, out int length)
    {
        length = ESCAPE_BYTES;
        if (escape[1] == UNICODE && ProofExportText.TryUnit(escape, out var unit))
            return (char)unit;

        length = 2;
        return ProofExportText.TrySimple(escape[1], out var simple) ? (char)simple : (char)escape[1];
    }

    #endregion
}
