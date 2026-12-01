using System.Collections.Frozen;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The spellings the language layer refuses, held against Lean's own reading of texts: every
/// token of Lean's spelled as the layer refuses (a refused word, a refused attribute, a command of
/// a hash sign of the layer's table) must stand where the lexer read exactly that, as the rules
/// read it: a name of one plain part, with a percent sign behind it where the list holds the word
/// so (<c>eval%</c>), or a command of a hash sign; else the lexer read something else there, and
/// a rule that looks for the spelling would not see it.
/// </summary>
internal static class ProofLeanSpellings
{
    #region Constants

    /// <summary>The words and the attributes the layer refuses by their spelling.</summary>
    public static readonly FrozenSet<string> REFUSED_WORDS = ProofLangWords.REFUSED.Concat(ProofLangWords.REFUSED_ATTRIBUTES).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Every spelling the layer refuses: those words and attributes, and every command of a hash sign of its table.</summary>
    public static readonly FrozenSet<string> REFUSED = REFUSED_WORDS.Concat(ProofLangHashCommands.ALL).ToFrozenSet(StringComparer.Ordinal);

    private const int SHOWN = 30;

    #endregion

    #region Functions

    /// <summary>
    /// Lean's tokens spelled as the layer refuses, counted by spelling, and those of them at a
    /// place where the lexer read something else. A text the lexer stopped in is refused whole,
    /// so what stands behind its fault is not looked at.
    /// </summary>
    /// <param name="texts">The texts, each with the name a message gives it.</param>
    /// <param name="readings">Lean's reading of each text, in the same order.</param>
    /// <returns>The counts by spelling, and every token the lexer read otherwise with its spelling and its place.</returns>
    public static (Dictionary<string, int> Spelled, List<(string Spelling, string Where)> Misread) Compare(IReadOnlyList<(string Name, string Text)> texts, IReadOnlyList<ProofLeanReading> readings)
    {
        var longest = REFUSED.Max(spelling => Encoding.UTF8.GetByteCount(spelling));
        var spelled = new Dictionary<string, int>(StringComparer.Ordinal);
        var misread = new List<(string Spelling, string Where)>();
        for (var index = 0; index < texts.Count; index++)
        {
            var reading = readings[index];
            var read = ProofLangLexer.Read(texts[index].Text);
            var stop = read.Fault is { } fault ? reading.Byte(fault.Offset) : int.MaxValue;
            var starts = read.Tokens.ToDictionary(token => reading.Byte(token.Offset));
            foreach (var (start, end, spelling) in reading.Spelled(longest).OrderBy(token => token.Start))
            {
                if (start >= stop || !REFUSED.Contains(spelling))
                    continue;

                spelled[spelling] = spelled.GetValueOrDefault(spelling) + 1;
                var found = starts.TryGetValue(start, out var token);
                if (found && IsReadAs(read, reading, token, end, spelling))
                    continue;

                var lexer = found ? $"{token.Kind} \"{Shown(read.Text.Substring(token.Offset, Math.Min(token.Length, SHOWN)))}\"" : "no token that starts there";
                misread.Add((spelling, $"{texts[index].Name} byte {start}: the lexer's {lexer}"));
            }
        }

        return (spelled, misread);
    }

    /// <summary>The counts, the largest first, for a line of a log.</summary>
    /// <param name="counts">The counts by spelling.</param>
    /// <returns>For example <c>#check 12, axiom 3</c>.</returns>
    public static string Counts(Dictionary<string, int> counts)
    {
        return string.Join(", ", counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}"));
    }

    #endregion

    #region Tools

    /// <summary>Whether the lexer's token at the start of Lean's is what the rules read as Lean's spelling, to Lean's end.</summary>
    private static bool IsReadAs(ProofLangText read, ProofLeanReading reading, ProofLangToken token, int end, string spelling)
    {
        if (spelling[0] == ProofLangHashCommands.HASH)
            return token.Kind == ProofLangTokenKind.HashWord && reading.Byte(token.End) == end && read.Span(token).SequenceEqual(spelling);

        return read.IsWord(token) && read.IsIn(token, REFUSED_WORDS, out var length) && reading.Byte(token.Offset + length) == end
               && read.Text.AsSpan(token.Offset, length).SequenceEqual(spelling);
    }

    private static string Shown(string text)
    {
        return text.ReplaceLineEndings(" ");
    }

    #endregion
}
