namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What of a message a document may carry. A program's message can name folders of the machine
/// that ran it (the item's folder, the profile, the home folder and the user's name with it), and
/// the controller normalises every message before it keeps it: the known roots become tokens
/// (<c>&lt;item&gt;</c>, <c>&lt;profile&gt;</c>, <c>&lt;toolchain&gt;</c>, <c>&lt;home&gt;</c>),
/// every other absolute path is cut to its last part, and the text is cut to 1,024 characters. A
/// writer holds what it is given to that once more: a message is cut to 1,024 characters, never
/// inside a surrogate pair, and a message that still holds an absolute path is not written at all:
/// <see cref="ProofSentences.MESSAGE_WITHHELD"/> stands in its place. Nothing here throws, since
/// a message can carry what a stranger wrote.
/// <para>
/// An absolute path is taken in every platform's shape: a slash or a backslash separates its parts
/// (a run of them is one); it starts with a slash and has two parts at least (so that a formula's
/// <c>/2</c> is no path), with a drive letter and a separator, with two separators and a name (a
/// share, but not behind a colon, as in an address), with the prefixes <c>\\?\</c> and
/// <c>\\.\</c>, or with <c>file:</c> and two separators. A path starts only at the start of the
/// text or behind a blank, a quote, an opening bracket, a sign of equality, a comma, a semicolon,
/// a colon or a pipe, and it ends where a blank, a quote, a bracket, a comma, a semicolon, a colon
/// or a pipe stands. A token's relative path (<c>&lt;profile&gt;/Mathlib/Order/Basic.olean</c>)
/// is none.
/// </para>
/// </summary>
public static class ProofDocumentText
{
    #region Constants

    private const string FILE_SCHEME = "file:";

    #endregion

    #region Functions

    /// <summary>The message as a document may carry it.</summary>
    /// <param name="message">The message as it was kept; null is none.</param>
    /// <returns>The message cut to <see cref="ProofResultWords.MAX_MESSAGE_CHARACTERS"/> characters, or the sentence that stands in for a message that names a path.</returns>
    public static string Kept(string? message)
    {
        if (string.IsNullOrEmpty(message))
            return "";

        var cut = Cut(message);
        return HoldsAbsolutePath(cut) ? ProofSentences.MESSAGE_WITHHELD : cut;
    }

    /// <summary>Whether a text holds an absolute path of a shape this class knows.</summary>
    /// <param name="text">The text; null holds none.</param>
    /// <returns>True when a path starts anywhere in it.</returns>
    public static bool HoldsAbsolutePath(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        for (var at = 0; at < text.Length; at++)
        {
            if (IsAbsolute(text, at))
                return true;
        }

        return false;
    }

    /// <summary>A text cut to the characters a message may have, never between the halves of a surrogate pair.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, or its first part.</returns>
    public static string Cut(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        const int CAP = ProofResultWords.MAX_MESSAGE_CHARACTERS;
        if (text.Length <= CAP)
            return text;

        return text[..(char.IsHighSurrogate(text[CAP - 1]) ? CAP - 1 : CAP)];
    }

    #endregion

    #region Tools

    private static bool IsAbsolute(string text, int at)
    {
        if (!IsBoundary(text, at))
            return false;

        if (Starts(text, at, FILE_SCHEME))
        {
            var after = at + FILE_SCHEME.Length;
            return after + 2 < text.Length && IsSeparator(text[after]) && IsSeparator(text[after + 1]) && !IsEnd(text[after + 2]);
        }

        // A device prefix: \\?\ or \\.\ in either kind of separator.
        if (at + 4 < text.Length && IsSeparator(text[at]) && IsSeparator(text[at + 1]) && text[at + 2] is '?' or '.' && IsSeparator(text[at + 3]))
            return !IsEnd(text[at + 4]);

        // A drive letter and a separator.
        if (at + 2 < text.Length && char.IsAsciiLetter(text[at]) && text[at + 1] == ':' && IsSeparator(text[at + 2]))
            return true;

        // Two separators and a name: a share; not behind a colon (https://host/... is an address).
        if (at + 2 < text.Length && IsSeparator(text[at]) && IsSeparator(text[at + 1]) && IsName(text[at + 2]))
            return at == 0 || text[at - 1] != ':';

        // A slash, a name and a second part behind it.
        if (text[at] != '/' || at + 1 >= text.Length || !IsName(text[at + 1]))
            return false;

        var end = at + 1;
        while (end < text.Length && !IsEnd(text[end]))
            end++;

        for (var separator = at + 1; separator + 1 < end; separator++)
        {
            if (IsSeparator(text[separator]) && IsName(text[separator + 1]))
                return true;
        }

        return false;
    }

    private static bool IsBoundary(string text, int at)
    {
        if (at == 0)
            return true;

        var before = text[at - 1];
        return char.IsWhiteSpace(before) || char.IsControl(before) || before is '"' or '\'' or '`' or '<' or '(' or '[' or '{' or '=' or ',' or ';' or ':' or '|';
    }

    private static bool IsEnd(char character)
    {
        return char.IsWhiteSpace(character) || char.IsControl(character)
            || character is '"' or '\'' or '`' or '<' or '>' or '|' or '(' or ')' or '[' or ']' or '{' or '}' or ',' or ';' or ':';
    }

    private static bool IsSeparator(char character)
    {
        return character is '/' or '\\';
    }

    private static bool IsName(char character)
    {
        return !IsEnd(character) && !IsSeparator(character);
    }

    private static bool Starts(string text, int at, string word)
    {
        return at + word.Length <= text.Length && text.AsSpan(at, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
