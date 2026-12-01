using System.Text;
using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Lean's own reading of one text, as the tool <c>Lean/Real/WitProofTokens.lean</c> wrote it: the
/// tokens with their kinds, the gaps Lean skips between them, the errors of Lean's reader, every
/// place a byte of the text's UTF-8; and the conversion of a place in the text (a unit of a .NET
/// string) to a byte.
/// </summary>
internal sealed class ProofLeanReading
{
    #region Fields

    private readonly Dictionary<(int Start, int End), string> m_tokens = [];
    private readonly List<(int Start, int End)> m_gaps = [];
    private readonly int[] m_bytes;
    private readonly byte[] m_utf8;
    private readonly List<(int At, string Message)> m_errors = [];

    #endregion

    #region Constructors

    /// <summary>
    /// Reads one line of the tool's output about a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The tool's line.</param>
    public ProofLeanReading(string text, JsonElement line)
    {
        Text = text;
        foreach (var token in line.GetProperty("tokens").EnumerateArray())
            m_tokens[(token[0].GetInt32(), token[1].GetInt32())] = token[2].GetString()!;

        foreach (var gap in line.GetProperty("gaps").EnumerateArray())
            m_gaps.Add((gap[0].GetInt32(), gap[1].GetInt32()));

        foreach (var error in line.GetProperty("errors").EnumerateArray())
            m_errors.Add((error[0].GetInt32(), error[1].GetString() ?? ""));

        m_utf8 = Encoding.UTF8.GetBytes(text);

        // The byte every unit of the text starts at, and the end.
        m_bytes = new int[text.Length + 1];
        var bytes = 0;
        for (var unit = 0; unit < text.Length; unit++)
        {
            m_bytes[unit] = bytes;
            if (char.IsHighSurrogate(text[unit]) && unit + 1 < text.Length && char.IsLowSurrogate(text[unit + 1]))
            {
                m_bytes[unit + 1] = bytes;
                bytes += 4;
                unit++;
                continue;
            }

            bytes += Encoding.UTF8.GetByteCount(text.AsSpan(unit, 1));
        }

        m_bytes[text.Length] = bytes;
    }

    #endregion

    #region Functions

    /// <summary>The byte a place of the text starts at.</summary>
    /// <param name="unit">The place, in units of the string.</param>
    /// <returns>The byte.</returns>
    public int Byte(int unit)
    {
        return m_bytes[unit];
    }

    /// <summary>Lean's tokens of at most a number of bytes, each with its place and its characters.</summary>
    /// <param name="longest">The most bytes of a token returned.</param>
    /// <returns>The tokens, in no particular order.</returns>
    public IEnumerable<(int Start, int End, string Spelling)> Spelled(int longest)
    {
        foreach (var ((start, end), _) in m_tokens)
        {
            if (end - start <= longest)
                yield return (start, end, Encoding.UTF8.GetString(m_utf8, start, end - start));
        }
    }

    /// <summary>The kind of Lean's token of exactly this stretch; null when Lean has none.</summary>
    /// <param name="start">Its first byte.</param>
    /// <param name="end">The byte after it.</param>
    /// <returns>The kind.</returns>
    public string? TokenAt(int start, int end)
    {
        return m_tokens.TryGetValue((start, end), out var kind) ? kind : null;
    }

    /// <summary>Whether Lean skips the whole stretch, between two tokens.</summary>
    /// <param name="start">Its first byte.</param>
    /// <param name="end">The byte after it.</param>
    /// <returns>True when one gap holds it.</returns>
    public bool IsSkipped(int start, int end)
    {
        return m_gaps.Any(gap => gap.Start <= start && end <= gap.End);
    }

    /// <summary>The first of Lean's tokens that overlaps a stretch, as its kind and its text; "nothing" when none does.</summary>
    /// <param name="start">Its first byte.</param>
    /// <param name="end">The byte after it.</param>
    /// <returns>The token, for a person to read.</returns>
    public string Overlapping(int start, int end)
    {
        var token = m_tokens.Where(pair => pair.Key.Start < end && start < pair.Key.End).OrderBy(pair => pair.Key.Start).Select(pair => (pair.Key, pair.Value)).FirstOrDefault();
        if (token.Value == null)
            return IsSkipped(start, end) ? "a gap" : "nothing";

        var text = Encoding.UTF8.GetString(m_utf8, token.Key.Start, Math.Min(token.Key.End - token.Key.Start, 40)).ReplaceLineEndings(" ");
        return $"{token.Value} \"{text}\"";
    }

    /// <summary>Lean's tokens that overlap a stretch, for a person to read.</summary>
    /// <param name="start">Its first byte.</param>
    /// <param name="end">The byte after it.</param>
    /// <returns>The tokens, as <c>kind[start,end)</c>.</returns>
    public string Around(int start, int end)
    {
        var near = m_tokens.Where(pair => pair.Key.Start < end && start < pair.Key.End).OrderBy(pair => pair.Key.Start).Take(4)
            .Select(pair => $"{pair.Value}[{pair.Key.Start},{pair.Key.End})");
        return string.Join(" ", near);
    }

    #endregion

    #region Properties

    /// <summary>The text.</summary>
    public string Text { get; }

    /// <summary>The errors Lean's reader of tokens met in the text: where, and what it said.</summary>
    public IReadOnlyList<(int At, string Message)> Errors => m_errors;

    /// <summary>How many tokens Lean read.</summary>
    public int Tokens => m_tokens.Count;

    #endregion
}
