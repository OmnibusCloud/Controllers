using System.Buffers;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The rule that a line holds no blank outside its strings. The exporter writes compact JSON:
/// no space, no tab and no carriage return between its tokens (a line feed ends the line and is
/// never inside one). A reader of JSON would skip such blanks, so two files that differ in them
/// would read as the same export; the canonical form has none, and a line that has one is
/// refused. A blank inside a string is text and stays.
/// <para>
/// Almost every line of an export holds none of the three bytes at all, which one search
/// settles. Only a line that holds one is walked, from string to string, without recursion and
/// without an allocation.
/// </para>
/// </summary>
internal static class ProofExportBlanks
{
    #region Constants

    /// <summary>What is wrong with a line that holds a blank outside its strings.</summary>
    public const string REASON = "a blank (a space, a tab or a carriage return) outside a string: the exporter writes none";

    private const byte QUOTE = (byte)'"';
    private const byte ESCAPE = (byte)'\\';

    private static readonly SearchValues<byte> BLANKS = SearchValues.Create(" \t\r"u8);
    private static readonly SearchValues<byte> BLANKS_AND_QUOTE = SearchValues.Create(" \t\r\""u8);
    private static readonly SearchValues<byte> QUOTE_AND_ESCAPE = SearchValues.Create("\"\\"u8);

    #endregion

    #region Functions

    /// <summary>
    /// Looks for a blank outside the strings of a line.
    /// </summary>
    /// <param name="line">The line, without its line feed.</param>
    /// <returns>True when a space, a tab or a carriage return stands outside a string.</returns>
    public static bool Outside(ReadOnlySpan<byte> line)
    {
        if (line.IndexOfAny(BLANKS) < 0)
            return false;

        while (true)
        {
            // Outside a string: nothing up to the next quote may be a blank.
            var stop = line.IndexOfAny(BLANKS_AND_QUOTE);
            if (stop < 0)
                return false;

            if (line[stop] != QUOTE)
                return true;

            line = line[(stop + 1)..];

            // Inside a string: on to the quote that closes it; a backslash takes the byte after
            // it along, so an escaped quote closes nothing. A string left open has no outside
            // after it, and is no JSON, which the line's reader says.
            while (true)
            {
                var end = line.IndexOfAny(QUOTE_AND_ESCAPE);
                if (end < 0 || line[end] == ESCAPE && end + 1 == line.Length)
                    return false;

                var closes = line[end] == QUOTE;
                line = line[(end + (closes ? 1 : 2))..];
                if (closes)
                    break;
            }
        }
    }

    #endregion
}
