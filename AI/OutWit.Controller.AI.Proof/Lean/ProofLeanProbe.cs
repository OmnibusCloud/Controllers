using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// How a Lean process shows that it has imported the profile: the report command of the controller's own module, asked
/// about names of its own. It serves both paths.
/// <para>
/// To a pooled process it is a question (<see cref="Question"/>). The read-eval-print loop does not say that an import
/// failed: Lean gives an empty environment and an error, and the loop answers with the number of that environment and
/// drops the error. Every text run there fails at its first word, and reads as an item whose challenge does not
/// elaborate: a verdict, and a false one. So the process is asked, in the environment its import left, for a constant of
/// the controller's module and a theorem of the library, and is taken for imported only when its answer is the one an
/// environment with both gives, with the nonce of the question (<see cref="IsShown"/>). Lean imports every module of a
/// header or none, and a module of a name that is there once is the module: the two names stand for the header.
/// </para>
/// <para>
/// To a fresh process it is a sign (<see cref="Signed"/>): the command stands behind the last import line, so it is the
/// first thing Lean elaborates once the import has ended, and what it says is the first thing Lean writes. The process
/// runner counts the item's cap from it (<see cref="Processes.ProofProcessRequest.SilenceCap"/>). Lean writes a message as soon
/// as its command has ended, but through the C library, which keeps what goes into a pipe until its buffer is full; so
/// the sign names a constant of a name longer than any such buffer, and the message, which repeats the name, passes
/// through. A failed import stops Lean before the sign. The sign adds no line, no declaration and no message at the
/// report's place, and every command of the item stands where it stood.
/// </para>
/// </summary>
internal static class ProofLeanProbe
{
    #region Constants

    /// <summary>A constant of the controller's own module: a definition.</summary>
    public const string OWN = "WitProof.reportFormat";

    /// <summary>A theorem of the library, in one of the first modules Mathlib is built of (<c>Mathlib.Logic.Relator</c>), so that the import of a small part of it has it too.</summary>
    public const string LIBRARY = "Relator.bi_total_eq";

    /// <summary>The length of the name in the sign, in characters: a C library's buffer before a pipe is of a few KiB, and of 64 KiB at the most.</summary>
    public const int SIGN_LENGTH = 128 << 10;

    /// <summary>The line of the question the report stands on.</summary>
    public const int QUESTION_LINE = 1;

    private const char SPACE = ' ';
    private const char LINE_FEED = '\n';
    private const string SIGN_NAME = "wit_proof_imported_";

    #endregion

    #region Functions

    /// <summary>
    /// The text a pooled process is asked in the environment its import left.
    /// </summary>
    /// <returns>The text: one command on one line.</returns>
    public static string Question()
    {
        return Report(OWN, LIBRARY) + LINE_FEED;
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
    /// An item's text with the sign behind its last import line, as a fresh process is given it: the same lines, every
    /// part of the item on its own.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException">The item is null.</exception>
    /// <exception cref="ArgumentException">The item's text has no import line.</exception>
    public static string Signed(ProofLeanItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var imports = ProofPoolReplProtocol.Header(item).TrimEnd(LINE_FEED);
        if (imports.Length == 0)
            throw new ArgumentException("The item's text imports nothing.", nameof(item));

        return imports + SPACE + Report(SIGN_NAME + new string('o', SIGN_LENGTH), OWN) + LINE_FEED + ProofPoolReplProtocol.Body(item);
    }

    #endregion

    #region Tools

    private static string Report(string name, string challenge)
    {
        return ProofLangPrelude.REPORT + SPACE + name + SPACE + challenge;
    }

    #endregion
}
