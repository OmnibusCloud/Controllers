using System.Globalization;
using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// Makes the one text a <c>check</c> item becomes: the same on the application, on the host and
/// on a node, so that every machine elaborates the same bytes.
/// <para>
/// The text, top to bottom: the profile's imports and the controller's own module; the item's
/// budget as a <c>set_option maxHeartbeats</c> line, which stands before anything of the item;
/// the namespaces the profile opens, then the item's, one <c>open</c> line an entry; the
/// challenge inside a namespace of the controller's own, under the measuring command, and that
/// command under the profile's budget (<see cref="ProofLangHeader.CHALLENGE_MAX_HEARTBEATS"/>,
/// set with <c>set_option ... in</c> for it alone); the solution under the same measuring command
/// and the item's budget (a declaration as it came, a proof body behind the challenge's head);
/// one command that reports on both.
/// </para>
/// <para>
/// The challenge's budget stands around its measuring command, not inside it: the heartbeats
/// measured are the challenge's own, without the scope the option opens and closes. It stands on
/// the measuring command's line, so that it takes no line of its own and every part keeps its
/// lines whatever the budgets are.
/// </para>
/// <para>
/// It takes a solution only as the sanitizer accepted it, with its challenge, and the item's
/// namespaces only as entries the sanitizer accepted: a text that did not pass cannot reach it.
/// </para>
/// </summary>
public static class ProofLangAssembler
{
    #region Constants

    /// <summary>
    /// The version of the assembled text's form: it changes whenever the assembler's output for the
    /// same inputs changes, or the text the controller elaborates a challenge alone in, which must
    /// give the challenge's theorem the context a solution has here. A challenge key holds it, so that
    /// items assembled otherwise never share a challenge's export. 2: the challenge alone stands after
    /// its copy in the controller's namespace, as a solution does.
    /// </summary>
    public const int VERSION = 2;

    private const char LINE_FEED = '\n';
    private const char SPACE = ' ';
    private const char DOT = '.';
    private const string IMPORT = "import ";
    private const string OPEN = "open ";
    private const string BUDGET = "set_option maxHeartbeats ";
    private const string SCOPED = " in ";
    private const string NAMESPACE = "namespace ";
    private const string END = "end ";
    private const string MEASURED = " \"{0}\" in";

    #endregion

    #region Functions

    /// <summary>
    /// Assembles the text of an item.
    /// </summary>
    /// <param name="header">What stands before anything of the item: the profile's imports and namespaces, the item's budget.</param>
    /// <param name="solution">The item's solution as the sanitizer accepted it; it carries its challenge.</param>
    /// <param name="open">The namespaces the item opens, each entry as the sanitizer accepted it, in order; null: none.</param>
    /// <returns>The text and the lines of its parts.</returns>
    /// <exception cref="ArgumentNullException">The header or the solution is null.</exception>
    /// <exception cref="ArgumentException">A module or a namespace of the header is no name.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The item's budget is below 1.</exception>
    public static ProofLangAssembly Assemble(ProofLangHeader header, ProofLangSolution solution, IReadOnlyList<ProofLangOpen>? open = null)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(solution);
        ArgumentOutOfRangeException.ThrowIfLessThan(header.MaxHeartbeats, 1);
        foreach (var name in header.Imports.Concat(header.Open))
        {
            if (ProofLangNameRules.Check(name) != null)
                throw new ArgumentException("The header names a module or a namespace that is no plain Lean name.", nameof(header));
        }

        var challenge = solution.Challenge;
        var text = new StringBuilder(challenge.Text.Length * 2 + solution.Text.Length + 512);
        var lines = 0;

        foreach (var module in header.Imports)
            Line(text, ref lines, IMPORT + module);

        Line(text, ref lines, IMPORT + ProofLangPrelude.MODULE);
        Line(text, ref lines, BUDGET + header.MaxHeartbeats.ToString(CultureInfo.InvariantCulture));
        if (header.Open.Count > 0)
            Line(text, ref lines, OPEN + string.Join(SPACE, header.Open));

        foreach (var entry in open ?? [])
            Line(text, ref lines, OPEN + entry.Text);

        var headerLines = new ProofLangSpan(1, lines);

        Line(text, ref lines, NAMESPACE + ProofLangPrelude.NAMESPACE);

        // The challenge is held to the profile's budget, never the item's: set for its measuring command alone, on that command's line.
        Line(text, ref lines, BUDGET + ProofLangHeader.CHALLENGE_MAX_HEARTBEATS.ToString(CultureInfo.InvariantCulture) + SCOPED
                              + ProofLangPrelude.MEASURE + string.Format(CultureInfo.InvariantCulture, MEASURED, ProofLangPrelude.CHALLENGE));
        var challengeLines = Part(text, ref lines, challenge.Text);
        Line(text, ref lines, END + ProofLangPrelude.NAMESPACE);

        // A proof body stands on lines of its own behind the challenge's head, so that its lines and columns are its own.
        Line(text, ref lines, ProofLangPrelude.MEASURE + string.Format(CultureInfo.InvariantCulture, MEASURED, ProofLangPrelude.SOLUTION));
        var headLines = solution.IsDeclaration ? default : Part(text, ref lines, challenge.Text.AsSpan(0, challenge.HeadLength));
        var solutionLines = Part(text, ref lines, solution.Text);

        Line(text, ref lines, ProofLangPrelude.REPORT + SPACE + challenge.Name + SPACE + ProofLangPrelude.NAMESPACE + DOT + challenge.Name);
        return new ProofLangAssembly(text.ToString(), headerLines, challengeLines, headLines, solutionLines, new ProofLangSpan(lines, lines));
    }

    #endregion

    #region Tools

    private static void Line(StringBuilder text, ref int lines, string line)
    {
        text.Append(line).Append(LINE_FEED);
        lines++;
    }

    /// <summary>
    /// Writes a part as it is, and a line feed behind it when it does not end with one.
    /// </summary>
    /// <returns>The lines the part takes.</returns>
    private static ProofLangSpan Part(StringBuilder text, ref int lines, ReadOnlySpan<char> part)
    {
        var first = lines + 1;
        text.Append(part);
        lines += part.Count(LINE_FEED);
        if (part.IsEmpty || part[^1] != LINE_FEED)
        {
            text.Append(LINE_FEED);
            lines++;
        }

        return new ProofLangSpan(first, lines);
    }

    #endregion
}
