namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// One reading of a Lean text in progress: the place reached, the line it is on, the tokens
/// made so far, the strings whose braces are open, and the first thing that could not be read.
/// The readers of the lexer share it; nothing of it outlives the reading.
/// </summary>
internal sealed class ProofLangScan
{
    #region Fields

    private readonly List<ProofLangToken> m_tokens;
    private readonly List<ProofLangBrace> m_braces = [];

    #endregion

    #region Constructors

    /// <summary>
    /// Starts the reading of a text.
    /// </summary>
    /// <param name="text">The text.</param>
    public ProofLangScan(string text)
    {
        Text = text;
        m_tokens = new List<ProofLangToken>(Math.Max(16, text.Length / 4));
    }

    #endregion

    #region Functions

    /// <summary>
    /// Adds the token that runs from a place to the place reached.
    /// </summary>
    /// <param name="kind">What the stretch is.</param>
    /// <param name="start">Where it starts.</param>
    /// <param name="line">The line it starts on.</param>
    /// <param name="unsure">Whether Lean may read it otherwise by what the text does not tell.</param>
    public void Add(ProofLangTokenKind kind, int start, int line, bool unsure = false)
    {
        m_tokens.Add(new ProofLangToken(kind, start, Position - start, line, unsure));
    }

    /// <summary>
    /// Stops the reading at a stretch that cannot be read with certainty. Only the first stop is kept.
    /// </summary>
    /// <param name="offset">Where the stretch starts.</param>
    /// <param name="length">How many units it takes.</param>
    /// <param name="line">The line it starts on.</param>
    /// <param name="reason">What is wrong, in a sentence.</param>
    public void Fail(int offset, int length, int line, string reason)
    {
        Fault ??= new ProofLangFault(offset, Math.Min(length, Text.Length - offset), line, ProofRefusalCodes.SYNTAX_ERROR, reason);
    }

    /// <summary>The last token made that Lean's parser sees: no blank and no comment.</summary>
    /// <returns>The token; null when there is none yet.</returns>
    public ProofLangToken? LastCode()
    {
        for (var index = m_tokens.Count - 1; index >= 0; index--)
        {
            if (!m_tokens[index].IsSkipped)
                return m_tokens[index];
        }

        return null;
    }

    /// <summary>The character at a place, or the character of no text when the place is past the end.</summary>
    /// <param name="index">The place.</param>
    /// <returns>The character; a NUL past the end.</returns>
    public char At(int index)
    {
        return index < Text.Length ? Text[index] : '\0';
    }

    /// <summary>Opens the brace of an interpolated string: what follows is code until the brace closes.</summary>
    /// <param name="brace">The string the brace belongs to.</param>
    public void Open(ProofLangBrace brace)
    {
        m_braces.Add(brace);
    }

    /// <summary>Counts a brace opened inside the code of an interpolated string.</summary>
    public void Deepen()
    {
        if (m_braces.Count > 0)
            m_braces[^1] = m_braces[^1] with { Depth = m_braces[^1].Depth + 1 };
    }

    /// <summary>
    /// Counts a closing brace inside the code of an interpolated string.
    /// </summary>
    /// <param name="brace">The string whose text goes on behind this brace, when the brace closes its code.</param>
    /// <returns>True when the brace closes the code of an interpolated string.</returns>
    public bool Close(out ProofLangBrace brace)
    {
        brace = default;
        if (m_braces.Count == 0)
            return false;

        brace = m_braces[^1];
        if (brace.Depth > 1)
        {
            m_braces[^1] = brace with { Depth = brace.Depth - 1 };
            return false;
        }

        m_braces.RemoveAt(m_braces.Count - 1);
        return true;
    }

    #endregion

    #region Properties

    /// <summary>The text.</summary>
    public string Text { get; }

    /// <summary>The place reached.</summary>
    public int Position { get; set; }

    /// <summary>The line of the place reached (the first line is 1).</summary>
    public int Line { get; set; } = 1;

    /// <summary>The tokens made so far.</summary>
    public List<ProofLangToken> Tokens => m_tokens;

    /// <summary>The first stretch that could not be read; null while everything could.</summary>
    public ProofLangFault? Fault { get; private set; }

    /// <summary>The innermost string whose brace is open; null when the reading is in no string's code.</summary>
    public ProofLangBrace? Innermost => m_braces.Count > 0 ? m_braces[^1] : null;

    #endregion
}
