namespace OutWit.Controller.AI.Vision.Live.Leaks;

/// <summary>
/// The names no line, document or archive may hold, from the file the command line names (<c>--names</c>): the fleet's
/// machine names, its users' names and its nodes' ids, one a line; a blank line and a line that starts with <c>#</c> are
/// skipped. This machine's own name is always looked for besides. No name is written into the tool.
/// </summary>
internal static class VisionLiveNames
{
    #region Functions

    /// <summary>
    /// Reads the names.
    /// </summary>
    /// <param name="path">The file; null when none was named.</param>
    /// <param name="machine">This machine's name.</param>
    /// <param name="error">Why the file cannot be read; null when it was read or none was named.</param>
    /// <returns>The names, each once, none blank; null when the file cannot be read.</returns>
    public static IReadOnlyList<string>? Read(string? path, string machine, out string? error)
    {
        error = null;
        var names = new List<string>();
        if (path != null)
        {
            try
            {
                names.AddRange(File.ReadAllLines(path).Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith('#')));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                error = $"the names file {path} cannot be read ({exception.GetType().Name})";
                return null;
            }
        }

        names.Add(machine);
        return [.. names.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    #endregion
}
