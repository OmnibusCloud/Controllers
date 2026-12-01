using System.Collections.Frozen;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// A Lean text as the lexer read it: its tokens, which in order are the text, and the first
/// stretch that could not be read, when there is one (the tokens then end before it).
/// </summary>
internal sealed class ProofLangText
{
    #region Constants

    /// <summary>The most units of a stretch that are looked at to show it: a shown token has 64 characters at most.</summary>
    private const int SHOWN_UNITS = 2 * ProofExportText.TOKEN_CHARACTERS;

    private const char DOT = '.';
    private const char BACKTICK = '`';

    #endregion

    #region Fields

    private readonly List<ProofLangToken> m_tokens;
    private int[]? m_code;

    #endregion

    #region Constructors

    /// <summary>
    /// Keeps a reading.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="tokens">Its tokens.</param>
    /// <param name="fault">The first stretch that could not be read.</param>
    public ProofLangText(string text, List<ProofLangToken> tokens, ProofLangFault? fault)
    {
        Text = text;
        m_tokens = tokens;
        Fault = fault;
    }

    #endregion

    #region Functions

    /// <summary>One of the tokens Lean's parser sees.</summary>
    /// <param name="at">Its place among them (<see cref="Code"/>).</param>
    /// <returns>The token.</returns>
    public ProofLangToken CodeToken(int at)
    {
        return m_tokens[Code[at]];
    }

    /// <summary>The characters of a token.</summary>
    /// <param name="token">The token.</param>
    /// <returns>Its stretch of the text.</returns>
    public ReadOnlySpan<char> Span(ProofLangToken token)
    {
        return Text.AsSpan(token.Offset, token.Length);
    }

    /// <summary>
    /// Whether a token is a word that Lean may read as a keyword: a name of one plain part. A
    /// name with a dot, or between guillemets, is a name whatever it spells.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns>True for a name of one plain part.</returns>
    public bool IsWord(ProofLangToken token)
    {
        return token.Kind == ProofLangTokenKind.Name && Span(token).IndexOfAny(DOT, ProofLangCharacters.NAME_OPEN) < 0;
    }

    /// <summary>Whether a token is a given word.</summary>
    /// <param name="token">The token.</param>
    /// <param name="word">The word.</param>
    /// <returns>True when the token is a name of one plain part spelled so.</returns>
    public bool IsWord(ProofLangToken token, string word)
    {
        return token.Kind == ProofLangTokenKind.Name && Span(token).SequenceEqual(word);
    }

    /// <summary>Whether a token is a given symbol.</summary>
    /// <param name="token">The token.</param>
    /// <param name="symbol">The symbol.</param>
    /// <returns>True when the token is that symbol.</returns>
    public bool IsSymbol(ProofLangToken token, string symbol)
    {
        return token.Kind == ProofLangTokenKind.Symbol && Span(token).SequenceEqual(symbol);
    }

    /// <summary>
    /// Whether a word is in a list, the word read with a percent sign directly behind it when
    /// the list holds it so (<c>eval%</c>).
    /// </summary>
    /// <param name="token">A token that is a word.</param>
    /// <param name="words">The list.</param>
    /// <returns>True when the list holds the word.</returns>
    public bool IsIn(ProofLangToken token, FrozenSet<string> words)
    {
        return IsIn(token, words, out _);
    }

    /// <summary>
    /// Whether a word is in a list, and how long the word is as the list holds it.
    /// </summary>
    /// <param name="token">A token that is a word.</param>
    /// <param name="words">The list.</param>
    /// <param name="length">The units of the text the word takes: the token's, and one more for a percent sign that belongs to the word.</param>
    /// <returns>True when the list holds the word.</returns>
    public bool IsIn(ProofLangToken token, FrozenSet<string> words, out int length)
    {
        var lookup = words.GetAlternateLookup<ReadOnlySpan<char>>();
        length = token.Length;
        if (lookup.Contains(Span(token)))
            return true;

        if (token.End >= Text.Length || Text[token.End] != ProofLangWords.PERCENT || !lookup.Contains(Text.AsSpan(token.Offset, token.Length + 1)))
            return false;

        length++;
        return true;
    }

    /// <summary>The parts of a name, a part between guillemets without them.</summary>
    /// <param name="token">A name, or a name behind a backtick.</param>
    /// <returns>The parts in order.</returns>
    public List<string> Parts(ProofLangToken token)
    {
        var name = Span(token);
        if (name.Length > 0 && name[0] == BACKTICK)
            name = name[1..];

        var parts = new List<string>();
        while (!name.IsEmpty)
        {
            int length;
            if (name[0] == ProofLangCharacters.NAME_OPEN)
            {
                length = name.IndexOf(ProofLangCharacters.NAME_CLOSE);
                parts.Add(name[1..length].ToString());
                length++;
            }
            else
            {
                length = name.IndexOf(DOT);
                length = length < 0 ? name.Length : length;
                parts.Add(name[..length].ToString());
            }

            // Behind a part stands a dot, or nothing.
            name = name[Math.Min(name.Length, length + 1)..];
        }

        return parts;
    }

    /// <summary>
    /// What a refusal shows of a stretch of the text: at most 64 characters on one plain line,
    /// with a blank for whatever would break the line or hide text.
    /// </summary>
    /// <param name="offset">Where the stretch starts.</param>
    /// <param name="length">How many units it takes.</param>
    /// <returns>The stretch as it may be shown.</returns>
    public string Shown(int offset, int length)
    {
        return ProofExportText.Token(Text.Substring(offset, Math.Min(length, Math.Min(SHOWN_UNITS, Text.Length - offset))));
    }

    #endregion

    #region Properties

    /// <summary>The text.</summary>
    public string Text { get; }

    /// <summary>The tokens in order.</summary>
    public IReadOnlyList<ProofLangToken> Tokens => m_tokens;

    /// <summary>The first stretch that could not be read; null when the whole text was read.</summary>
    public ProofLangFault? Fault { get; }

    /// <summary>
    /// The places, in <see cref="Tokens"/>, of the tokens Lean's parser sees: everything but
    /// blanks and the comments that are skipped between tokens. A documentation comment of a
    /// declaration is among them: it belongs to the command it stands before.
    /// </summary>
    public int[] Code
    {
        get
        {
            if (m_code != null)
                return m_code;

            var code = new List<int>(m_tokens.Count / 2 + 1);
            for (var index = 0; index < m_tokens.Count; index++)
            {
                if (!m_tokens[index].IsSkipped)
                    code.Add(index);
            }

            return m_code = [.. code];
        }
    }

    #endregion
}
