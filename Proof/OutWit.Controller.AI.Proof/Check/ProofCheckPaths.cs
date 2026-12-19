namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The shapes of a path in a message, as every platform spells one: a separator is a slash or a
/// backslash, and a run of them is one (a path shown as a string literal doubles its
/// backslashes); an absolute path starts with a slash (two parts at least, so that a lone
/// <c>/2</c> of a formula is no path), a drive letter, two separators (a share), the prefixes
/// <c>\\?\</c> and <c>\\.\</c>, or a <c>file:</c> address. A path ends at a blank, a quote, a
/// bracket, a comma, a semicolon or a colon (Lean writes <c>file:line:column</c>).
/// </summary>
internal static class ProofCheckPaths
{
    #region Constants

    private const string FILE_SCHEME = "file:";
    private const string LOCALHOST = "localhost";

    #endregion

    #region Functions

    /// <summary>Whether a character separates the parts of a path.</summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a slash and a backslash.</returns>
    public static bool IsSeparator(char character)
    {
        return character is '/' or '\\';
    }

    /// <summary>Whether a character ends a path.</summary>
    /// <param name="character">The character.</param>
    /// <returns>True for a blank, a control character, a quote, a bracket, a comma, a semicolon, a colon or a pipe.</returns>
    public static bool IsEnd(char character)
    {
        return char.IsWhiteSpace(character) || char.IsControl(character)
            || character is '"' or '\'' or '`' or '<' or '>' or '|' or '(' or ')' or '[' or ']' or '{' or '}' or ',' or ';' or ':';
    }

    /// <summary>Whether a character may stand right before a path: the text's start, a blank, a quote, a bracket, a sign of equality, a comma, a semicolon or a colon.</summary>
    /// <param name="text">The text.</param>
    /// <param name="at">Where the path would start.</param>
    /// <returns>True when a path may start there.</returns>
    public static bool IsBoundary(string text, int at)
    {
        if (at == 0)
            return true;

        var before = text[at - 1];
        return char.IsWhiteSpace(before) || char.IsControl(before)
            || before is '"' or '\'' or '`' or '<' or '(' or '[' or '{' or '=' or ',' or ';' or ':' or '|';
    }

    /// <summary>
    /// The places right after the prefixes a root may stand behind at a place of a text: the
    /// place itself, and behind <c>file://</c> (with <c>localhost</c>, and the slash before a
    /// drive letter), <c>\\?\</c>, <c>\\.\</c> and their forward-slash forms.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The place.</param>
    /// <returns>The places a root may start at, the place itself first.</returns>
    public static IEnumerable<int> RootStarts(string text, int at)
    {
        yield return at;

        if (Scheme(text, at, out var after))
        {
            yield return after;
            if (Matches(text, after, LOCALHOST))
                yield return after + LOCALHOST.Length;

            if (after < text.Length && IsSeparator(text[after]) && IsDrive(text, after + 1))
                yield return after + 1;
        }

        if (Device(text, at) is > 0 and var device)
            yield return at + device;
    }

    /// <summary>
    /// Whether an absolute path of a shape this class knows starts at a place, and where its own
    /// parts start (behind a scheme, a device prefix or a drive letter, whose colons belong to it).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The place; a path starts only where <see cref="IsBoundary"/> holds.</param>
    /// <param name="body">Where its parts start.</param>
    /// <returns>True when an absolute path starts there.</returns>
    public static bool IsAbsolute(string text, int at, out int body)
    {
        body = at;
        if (at >= text.Length || !IsBoundary(text, at))
            return false;

        if (Scheme(text, at, out var after))
        {
            body = after;
            if (Matches(text, body, LOCALHOST))
                body += LOCALHOST.Length;

            if (body < text.Length && IsSeparator(text[body]) && IsDrive(text, body + 1))
                body += 3;

            return body < text.Length && !IsEnd(text[body]);
        }

        var device = Device(text, at);
        if (device > 0)
        {
            body = at + device;
            if (IsDrive(text, body))
                body += 2;

            return body < text.Length && !IsEnd(text[body]);
        }

        if (IsDrive(text, at) && at + 2 < text.Length && IsSeparator(text[at + 2]))
        {
            body = at + 2;
            return true;
        }

        // Two separators and a name: a share; but not behind a scheme's colon (https://host/... is an address, no path of the machine).
        if (at + 2 < text.Length && IsSeparator(text[at]) && IsSeparator(text[at + 1]) && IsName(text[at + 2]))
            return at == 0 || text[at - 1] != ':';

        // A slash and a name, and a second part behind it: one part alone is no path (a formula's "/2").
        if (text[at] != '/' || at + 1 >= text.Length || !IsName(text[at + 1]))
            return false;

        var end = End(text, at);
        var second = text.IndexOfAny(['/', '\\'], at + 1, end - at - 1);
        return second > 0 && second + 1 < end && IsName(text[second + 1]);
    }

    /// <summary>Where a path that goes on at a place ends: at the first character that ends a path.</summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The place.</param>
    /// <returns>The place right after the path.</returns>
    public static int End(string text, int at)
    {
        var end = at;
        while (end < text.Length && !IsEnd(text[end]))
            end++;

        return end;
    }

    /// <summary>The last part of a path: the text after its last separator, or before it when the path ends with one.</summary>
    /// <param name="path">The path, its prefix and drive included.</param>
    /// <returns>The last part; empty when it has none.</returns>
    public static ReadOnlySpan<char> Last(ReadOnlySpan<char> path)
    {
        var trimmed = path.TrimEnd("/\\");
        var separator = trimmed.LastIndexOfAny('/', '\\');
        return separator < 0 ? trimmed : trimmed[(separator + 1)..];
    }

    /// <summary>
    /// Whether a root stands at a place of a text: character for character, case aside, a
    /// separator of the root matching a run of separators of the text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="at">The place.</param>
    /// <param name="root">The root, its separators either way round.</param>
    /// <param name="length">The characters of the text it took.</param>
    /// <returns>True when the root stands there and the text goes on with no letter, digit or underscore right behind it.</returns>
    public static bool MatchRoot(string text, int at, string root, out int length)
    {
        length = 0;
        var position = at;
        foreach (var character in root)
        {
            if (position >= text.Length)
                return false;

            if (IsSeparator(character))
            {
                if (!IsSeparator(text[position]))
                    return false;

                while (position < text.Length && IsSeparator(text[position]))
                    position++;

                continue;
            }

            if (char.ToUpperInvariant(text[position]) != char.ToUpperInvariant(character))
                return false;

            position++;
        }

        if (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '_'))
            return false;

        length = position - at;
        return true;
    }

    #endregion

    #region Tools

    /// <summary>Whether <c>file:</c> and two separators stand at a place, and where they end.</summary>
    private static bool Scheme(string text, int at, out int after)
    {
        after = at + FILE_SCHEME.Length + 2;
        return Matches(text, at, FILE_SCHEME) && after <= text.Length && IsSeparator(text[after - 2]) && IsSeparator(text[after - 1]);
    }

    /// <summary>The length of a device prefix at a place (<c>\\?\</c>, <c>\\.\</c>, with <c>UNC\</c> behind it), or 0.</summary>
    private static int Device(string text, int at)
    {
        if (at + 4 > text.Length || !IsSeparator(text[at]) || !IsSeparator(text[at + 1]) || text[at + 2] is not ('?' or '.') || !IsSeparator(text[at + 3]))
            return 0;

        return Matches(text, at + 4, "UNC") && at + 7 < text.Length && IsSeparator(text[at + 7]) ? 8 : 4;
    }

    private static bool IsDrive(string text, int at)
    {
        return at + 1 < text.Length && char.IsAsciiLetter(text[at]) && text[at + 1] == ':';
    }

    private static bool IsName(char character)
    {
        return !IsEnd(character) && !IsSeparator(character);
    }

    private static bool Matches(string text, int at, string word)
    {
        return at + word.Length <= text.Length && text.AsSpan(at, word.Length).Equals(word, StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
