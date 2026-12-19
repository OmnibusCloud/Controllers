using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// How a Lean process shows that it has imported the profile, on either path: a pooled one by its answer to a
/// question, a fresh one by a sign it gives when the import ends.
/// <para>
/// The question (<see cref="Question"/>). The read-eval-print loop does not say that an import failed: Lean gives an
/// empty environment and an error, and the loop answers with the number of that environment and drops the error.
/// Every text run there fails at its first word, and reads as an item whose challenge does not elaborate: a verdict,
/// and a false one. So the process is asked, in the environment its import left, for the report of the controller's own
/// module about one of its constants and a theorem of the library, and is taken for imported only when its answer is
/// the one an environment with both gives, with the nonce of the question (<see cref="IsShown"/>). Lean imports every
/// module of a header or none of them, so the two stand for the whole header.
/// </para>
/// <para>
/// The sign (<see cref="Signed"/>). A fresh process is given its text with one command more, behind the last import line
/// and on it: Lean's own <c>#print</c> of a string. It is the first thing Lean elaborates once the import has ended, and what it
/// says is the first thing Lean writes; the process runner counts the text's cap from it
/// (<see cref="Processes.ProofProcessRequest.SilenceCap"/>). Lean writes a message as soon as its command has ended, but
/// through the C library, which keeps what goes into a pipe until its buffer is full; so the string is longer than any
/// such buffer, and passes through. A failed import stops Lean before the sign. The sign adds no line and no
/// declaration, and every command of the text stands where it stood.
/// </para>
/// </summary>
internal static class ProofLeanProbe
{
    #region Constants

    /// <summary>A constant of the controller's own module: a definition.</summary>
    public const string OWN = "WitProof.reportFormat";

    /// <summary>A theorem of the library, in one of the first modules Mathlib is built of (<c>Mathlib.Logic.Relator</c>), so that the import of a small part of it has it too.</summary>
    public const string LIBRARY = "Relator.bi_total_eq";

    /// <summary>The length of the sign's string, in characters: a C library's buffer before a pipe is of a few KiB, and of 64 KiB at the most.</summary>
    public const int SIGN_LENGTH = 128 << 10;

    /// <summary>The line of the question the report stands on.</summary>
    public const int QUESTION_LINE = 1;

    private const char SPACE = ' ';
    private const char LINE_FEED = '\n';
    private const string PRINT = " #print \"imported ";
    private const string PRINT_END = "\"";

    #endregion

    #region Functions

    /// <summary>
    /// The text a pooled process is asked in the environment its import left.
    /// </summary>
    /// <returns>The text: one command on one line.</returns>
    public static string Question()
    {
        return ProofLangPrelude.REPORT + SPACE + OWN + SPACE + LIBRARY + LINE_FEED;
    }

    /// <summary>
    /// Whether the answer to the question shows the controller's module and the library, in the words of the report:
    /// the one report at its place, repeating the nonce, the module's definition and the library's theorem both there,
    /// and no error.
    /// </summary>
    /// <param name="output">What the process said of the question; its report stands on <see cref="QUESTION_LINE"/>.</param>
    /// <param name="nonce">The nonce the question was given.</param>
    /// <returns>True when both are there.</returns>
    /// <exception cref="ArgumentNullException">The output is null.</exception>
    public static bool IsShown(ProofLeanOutput output, string nonce)
    {
        ArgumentNullException.ThrowIfNull(output);

        return output is { Errors: 0, Unreadable: 0, OverlongLines: 0, Candidates: 1 }
            && ProofLeanReport.Parse(output.ReportTexts[0]) is { Kind: ProofLeanReport.KIND_DEFINITION, ChallengeKind: ProofLeanReport.KIND_THEOREM, Name: OWN } report
            && string.Equals(report.Nonce, nonce, StringComparison.Ordinal);
    }

    /// <summary>
    /// A text with the sign behind its last import line, as a fresh process is given it: the same lines, and every one
    /// but that the same.
    /// </summary>
    /// <param name="text">The text, its lines ended by line feeds.</param>
    /// <param name="importLines">How many of its first lines import modules; at least one.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    /// <exception cref="ArgumentException">The text has not that many lines, or none that imports.</exception>
    public static string Signed(string text, int importLines)
    {
        ArgumentNullException.ThrowIfNull(text);

        var end = -1;
        for (var line = 0; line < importLines && (line == 0 || end >= 0); line++)
            end = text.IndexOf(LINE_FEED, end + 1);

        return importLines > 0 && end > 0
            ? text.Insert(end, PRINT + new string('o', SIGN_LENGTH) + PRINT_END)
            : throw new ArgumentException("The text has no import lines, or fewer than it was said to have.", nameof(importLines));
    }

    #endregion
}
