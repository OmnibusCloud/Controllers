namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// A table of a Markdown document as the tests read it: its header, and its rows as their cells,
/// trimmed, the rule under the header left out.
/// </summary>
internal sealed class ProofMarkdownTable
{
    #region Constructors

    /// <summary>Makes a table of its header and rows.</summary>
    /// <param name="header">The header's cells.</param>
    /// <param name="rows">The rows' cells.</param>
    public ProofMarkdownTable(IReadOnlyList<string> header, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        Header = header;
        Rows = rows;
    }

    #endregion

    #region Functions

    /// <summary>The cells of one column, in the rows' order.</summary>
    /// <param name="index">The column, from 0.</param>
    /// <returns>The cells.</returns>
    public IReadOnlyList<string> Column(int index)
    {
        return [.. Rows.Select(row => row[index])];
    }

    /// <summary>The row whose first cell is the text.</summary>
    /// <param name="first">The first cell, as written.</param>
    /// <returns>The row's cells.</returns>
    /// <exception cref="InvalidOperationException">No row, or more than one, has it.</exception>
    public IReadOnlyList<string> Row(string first)
    {
        var rows = Rows.Where(row => row[0] == first).ToList();
        return rows.Count == 1 ? rows[0] : throw new InvalidOperationException($"{rows.Count} rows begin with '{first}'");
    }

    #endregion

    #region Properties

    /// <summary>The header's cells.</summary>
    public IReadOnlyList<string> Header { get; }

    /// <summary>The rows' cells.</summary>
    public IReadOnlyList<IReadOnlyList<string>> Rows { get; }

    #endregion
}
