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

        Errors = line.GetProperty("errors").GetArrayLength();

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

    /// <summary>How many errors Lean's reader of tokens met in the text.</summary>
    public int Errors { get; }

    /// <summary>How many tokens Lean read.</summary>
    public int Tokens => m_tokens.Count;

    #endregion
}
