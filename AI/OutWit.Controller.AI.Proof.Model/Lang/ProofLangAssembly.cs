namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The one text a <c>check</c> item becomes, and the lines of its parts, so that whoever reads
/// Lean's messages about the text can say which part a message is about. The same header and
/// item give the same text, byte for byte, on every machine.
/// <para>
/// The lines of the challenge and of the solution are the item's texts, unchanged. The lines
/// between the parts are the controller's own: the namespace of the challenge, the profile's
/// budget of the challenge on its measuring command's line, and the commands that measure and
/// report. The lines of every part are the same whatever the budgets are.
/// </para>
/// </summary>
public sealed class ProofLangAssembly
{
    #region Constructors

    internal ProofLangAssembly(string text, ProofLangSpan header, ProofLangSpan challenge, ProofLangSpan head, ProofLangSpan solution, ProofLangSpan report)
    {
        Text = text;
        Header = header;
        Challenge = challenge;
        Head = head;
        Solution = solution;
        Report = report;
    }

    #endregion

    #region Properties

    /// <summary>The text: every line ends with a line feed.</summary>
    public string Text { get; }

    /// <summary>The lines before anything of the item: the imports, the item's budget, the opened namespaces.</summary>
    public ProofLangSpan Header { get; }

    /// <summary>The lines of the challenge, as it came.</summary>
    public ProofLangSpan Challenge { get; }

    /// <summary>
    /// The lines of the challenge's head, written a second time before a solution that is a
    /// proof body: the challenge up to and including its first <c>:=</c> outside brackets. Empty when the solution
    /// is a declaration.
    /// </summary>
    public ProofLangSpan Head { get; }

    /// <summary>The lines of the solution, as it came.</summary>
    public ProofLangSpan Solution { get; }

    /// <summary>The line of the command that reports what the solution declared.</summary>
    public ProofLangSpan Report { get; }

    #endregion
}
