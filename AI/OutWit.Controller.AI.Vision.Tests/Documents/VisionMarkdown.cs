namespace OutWit.Controller.AI.Vision.Tests.Documents;

/// <summary>
/// Reads and writes the fenced blocks of a Markdown file of the repository that follow a marker line
/// (<c>&lt;!-- example: name --&gt;</c>): the README's examples, which the code writes.
/// </summary>
internal static class VisionMarkdown
{
    #region Constants

    private const string FENCE = "```";

    #endregion

    #region Functions

    /// <summary>The fenced block that follows a marker line.</summary>
    /// <param name="text">The document, with line feeds.</param>
    /// <param name="name">The example's name.</param>
    /// <returns>The block's content, without its fences.</returns>
    /// <exception cref="InvalidOperationException">No such marker, or no block right after it.</exception>
    public static string Block(string text, string name)
    {
        var lines = text.Split('\n');
        var (start, end) = BlockLines(lines, name);
        return string.Join("\n", lines[(start + 1)..end]);
    }

    /// <summary>A document with the content of the block after a marker replaced.</summary>
    /// <param name="text">The document, with line feeds.</param>
    /// <param name="name">The example's name.</param>
    /// <param name="content">The new content, without fences.</param>
    /// <returns>The document.</returns>
    public static string Replace(string text, string name, string content)
    {
        var lines = text.Split('\n');
        var (start, end) = BlockLines(lines, name);
        return string.Join("\n", lines[..(start + 1)].Concat(content.Split('\n')).Concat(lines[end..]));
    }

    /// <summary>The names of every marker of a document, in their order.</summary>
    /// <param name="text">The document, with line feeds.</param>
    /// <returns>The names.</returns>
    public static List<string> Markers(string text)
    {
        return [.. text.Split('\n').Where(line => line.StartsWith("<!-- example: ", StringComparison.Ordinal)).Select(line => line["<!-- example: ".Length..^" -->".Length])];
    }

    #endregion

    #region Tools

    /// <summary>The line of the block's opening fence and the line of its closing fence.</summary>
    private static (int Start, int End) BlockLines(string[] lines, string name)
    {
        var marker = Array.IndexOf(lines, $"<!-- example: {name} -->");
        if (marker < 0 || marker + 1 >= lines.Length || !lines[marker + 1].StartsWith(FENCE, StringComparison.Ordinal))
            throw new InvalidOperationException($"no block after the marker '{name}'");

        for (var index = marker + 2; index < lines.Length; index++)
        {
            if (lines[index] == FENCE)
                return (marker + 1, index);
        }

        throw new InvalidOperationException($"the block of '{name}' has no closing fence");
    }

    #endregion
}
