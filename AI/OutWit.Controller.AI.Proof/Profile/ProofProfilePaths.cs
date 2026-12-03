namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Paths of the store: from a name with forward slashes, and as the file system follows them, with
/// every link on the way resolved.
/// </summary>
internal static class ProofProfilePaths
{
    #region Constants

    private const int MOST_LINKS = 64;

    #endregion

    #region Functions

    /// <summary>The path of a file below a folder, by its name with forward slashes.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="name">The name.</param>
    /// <returns>The path, with the platform's own separators.</returns>
    public static string Of(string folder, string name)
    {
        return Path.Combine(folder, name.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>
    /// The path with every link in it resolved, symbolic ones and junctions: where it really leads.
    /// A part that is not there is kept as it is.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The resolved full path.</returns>
    /// <exception cref="IOException">The links on the way lead in a circle.</exception>
    public static string Resolve(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var links = 0;
        while (true)
        {
            var root = Path.GetPathRoot(full)!;
            var parts = full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            var at = root;
            string? next = null;
            for (var index = 0; index < parts.Length; index++)
            {
                at = Path.Combine(at, parts[index]);
                if (new DirectoryInfo(at).LinkTarget is not { } target)
                    continue;

                if (++links > MOST_LINKS)
                    throw new IOException("The links of a path lead in a circle.");

                // The rest of the path goes on from where the link leads.
                var led = Path.GetFullPath(target, Path.GetDirectoryName(at)!);
                next = Path.Combine([led, .. parts[(index + 1)..]]);
                break;
            }

            if (next == null)
                return full;

            full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(next));
        }
    }

    /// <summary>
    /// Whether a resolved path is below a resolved folder, and not the folder itself.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="folder">The folder.</param>
    /// <returns>True when it is below.</returns>
    public static bool IsBelow(string path, string folder)
    {
        var start = Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar;
        return path.Length > start.Length && path.StartsWith(start, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
