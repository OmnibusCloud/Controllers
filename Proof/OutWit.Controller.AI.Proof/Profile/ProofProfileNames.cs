namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The names of files an archive may unpack to, and a list may hold: relative, with forward slashes,
/// made of plain printable ASCII, and the same file on every platform. Refused are an absolute
/// path, a drive letter, <c>.</c> and <c>..</c>, a backslash, the characters Windows takes no file
/// by, the names of its devices with or without an extension (<c>nul</c>, <c>com1.txt</c>), and a
/// part that ends with a dot or a blank, which Windows drops. The rules are the same on every
/// platform, so an archive is refused everywhere or nowhere.
/// </summary>
internal static class ProofProfileNames
{
    #region Constants

    /// <summary>The longest name taken, in characters.</summary>
    public const int LONGEST = 1024;

    private const string FORBIDDEN = "\\:*?\"<>|";

    private static readonly HashSet<string> DEVICES = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    #endregion

    #region Functions

    /// <summary>
    /// Looks at a name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>Why it is refused, in words; null when it is taken.</returns>
    public static string? Refusal(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (name.Length == 0)
            return "an empty name";

        if (name.Length > LONGEST)
            return $"a name of {name.Length} characters";

        if (name[0] == '/')
            return "an absolute path";

        foreach (var character in name)
        {
            if (character is < ' ' or > '~')
                return "a character that is not plain ASCII";

            if (FORBIDDEN.Contains(character))
                return $"the character {character}";
        }

        foreach (var part in name.Split('/'))
        {
            if (part.Length == 0)
                return "an empty part";

            if (part is "." or "..")
                return $"the part {part}";

            if (part[^1] is '.' or ' ')
                return "a part that ends with a dot or a blank";

            var dot = part.IndexOf('.');
            if (DEVICES.Contains(dot < 0 ? part : part[..dot].TrimEnd()))
                return "the name of a device";
        }

        return null;
    }

    /// <summary>
    /// Where a symbolic link leads, when that is inside its archive: the target is relative, goes up
    /// only at its start, and ends at or below the archive's top.
    /// </summary>
    /// <param name="link">The link's own name, already taken.</param>
    /// <param name="target">The text of its target.</param>
    /// <returns>The name it leads to, empty for the top itself; null when the target is refused.</returns>
    public static string? Target(string link, string target)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(target);

        var parts = new List<string>(link.Split('/')[..^1]);
        var rest = target;
        while (rest == ".." || rest.StartsWith("../", StringComparison.Ordinal))
        {
            if (parts.Count == 0)
                return null;

            parts.RemoveAt(parts.Count - 1);
            rest = rest.Length == 2 ? "" : rest[3..];
        }

        if (rest.Length > 0)
        {
            if (Refusal(rest) != null)
                return null;

            parts.AddRange(rest.Split('/'));
        }
        else if (target.Length == 0)
        {
            return null;
        }

        return string.Join('/', parts);
    }

    #endregion
}
