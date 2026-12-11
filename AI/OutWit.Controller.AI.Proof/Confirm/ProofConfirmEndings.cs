using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// How an ending of the toolchain's comparator, judging two exports, maps to an execution and an
/// outcome: the table of the documents, pinned to the messages of this comparator's version
/// (<see cref="VERIFIER"/>) as it writes them, and held by fixtures of its real endings.
/// <para>
/// Our own record of a cap or a cancel decides first, whatever the program said; a signal is a
/// crash. Then the exit code and what it printed, line for line: exit 0 with the kernel's
/// acceptance and "Your solution is okay!" is an acceptance; exit 1 with one error line of the
/// statement check or the axiom check, or of a constant only the proof uses that the solution's
/// export lacks, and nothing on standard output (no kernel ran), is that refusal; exit 1 with the
/// kernel's rejection on standard output and "Lean default exited with 1"
/// as the one error line is the kernel's rejection; exit 2 (it could not start: no <c>which</c>,
/// <c>git</c> or <c>env</c>, a configuration it cannot read) and a constant the challenge's export
/// lacks are a matter of the node's setup or of the package, not of the proof. Anything else,
/// another line among them included, is a crash: an ending the controller does not know is never
/// a rejection. Each kept line is the program's own message; the caller normalises it.
/// </para>
/// </summary>
internal static class ProofConfirmEndings
{
    #region Constants

    /// <summary>The verifier's identity, which a confirmation key holds: the program and the toolchain's version this table is pinned to.</summary>
    public const string VERIFIER = "lake comparator 4.36.0";

    /// <summary>What the comparator writes on standard error when it runs without its own sandbox, as a confirmation does.</summary>
    public const string NO_SANDBOX = "WARNING: Sandbox disabled, this run is not trustworthy.";

    /// <summary>What it writes on standard output before Lean's kernel replays the solution.</summary>
    public const string KERNEL_RUNNING = "Running Lean default kernel on solution";

    /// <summary>What it writes when Lean's kernel accepted the solution.</summary>
    public const string KERNEL_ACCEPTS = "Lean default kernel accepts the solution";

    /// <summary>What it writes when Lean's kernel rejected the solution.</summary>
    public const string KERNEL_REJECTS = "Lean default kernel rejected the solution";

    /// <summary>Its last line of an acceptance.</summary>
    public const string OKAY = "Your solution is okay!";

    /// <summary>Its error line when Lean's kernel ended with 1: the kernel's rejection (its checker runs silent and says nothing itself).</summary>
    public const string KERNEL_EXITED = "error: Lean default exited with 1";

    /// <summary>
    /// The error line, before any kernel ran, of a solution's export that lacks a constant only its proof uses (a
    /// name in quotes follows): the proof cannot be checked, and the toolchain's exporter, which writes everything a
    /// constant rests on, never makes such an export, so it is the proof's rejection and no matter of the machine.
    /// It is not one of <see cref="REFUSALS"/>, which the statement check reads too: that judges statements alone.
    /// </summary>
    public const string PROOF_LACKS = "error: Constant not found in solution '";

    private const int EXIT_ACCEPTED = 0;
    private const int EXIT_JUDGED = 1;
    private const int EXIT_NOT_STARTED = 2;
    private const char QUOTE = '\'';

    /// <summary>
    /// The error lines of a refusal before any kernel ran, by their opening (a name in quotes follows), and the
    /// outcome of each. A constant the solution's export lacks is named with a colon when it is a theorem or
    /// an axiom that is compared, and without one when a compared statement uses it: the statements are not
    /// the same either way.
    /// </summary>
    public static readonly IReadOnlyList<(string Opening, string Outcome)> REFUSALS =
    [
        ("error: Const does not match between challenge and target '", ProofResultWords.STATEMENT_MISMATCH),
        ("error: Challenge and solution theorem statement do not match: '", ProofResultWords.STATEMENT_MISMATCH),
        ("error: Const not found in solution: '", ProofResultWords.STATEMENT_MISMATCH),
        ("error: Const not found in solution '", ProofResultWords.STATEMENT_MISMATCH),
        ("error: Illegal axiom detected: '", ProofResultWords.AXIOMS_REFUSED)
    ];

    /// <summary>
    /// The error lines of a challenge's export that lacks a constant the judgement needs (a
    /// permitted axiom or a primitive of the kernel), with and without the colon the two places
    /// of the comparator write: the package's matter, not the proof's.
    /// </summary>
    public static readonly IReadOnlyList<string> CHALLENGE_LACKS = ["error: Const not found in challenge: '", "error: Const not found in challenge '"];

    #endregion

    #region Functions

    /// <summary>
    /// Classifies one ending of the comparator.
    /// </summary>
    /// <param name="process">How the process ended: our record of a cap or a cancel, the exit code, the end of standard error.</param>
    /// <param name="output">Its lines of standard output, in order.</param>
    /// <param name="unreadable">How many lines of standard output could not be read (too long, or past the bound).</param>
    /// <returns>The execution and the outcome (the words of the documents), and the line that decided them, as the program wrote it; empty when none did.</returns>
    /// <exception cref="ArgumentNullException">The process or the output is null.</exception>
    public static (string Execution, string Outcome, string Message) Classify(ProofProcessResult process, IReadOnlyList<string> output, long unreadable = 0)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(output);

        var said = Lines(process.ErrorTail.Split('\n')).Where(line => line != NO_SANDBOX).ToList();
        var last = said.Count > 0 ? said[^1] : "";
        switch (process.Ending)
        {
            case ProofProcessEnding.NotStarted:
                return (ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, process.StartError);
            case ProofProcessEnding.Cancelled:
                return (ProofResultWords.CANCELLED, ProofResultWords.UNDETERMINED, "");
            case ProofProcessEnding.TimedOut:
                return (ProofResultWords.TIMEOUT, ProofResultWords.UNDETERMINED, "");
            case ProofProcessEnding.MemoryCapped:
                return (ProofResultWords.MEMORY_CAP, ProofResultWords.UNDETERMINED, "");
            case ProofProcessEnding.Signaled:
                return Crashed(last);
        }

        var printed = Lines(output).ToList();
        if (unreadable > 0 || process.OutputDropped > 0)
            return Crashed(last);

        return process.ExitCode switch
        {
            EXIT_ACCEPTED when said.Count == 0 && printed.SequenceEqual([KERNEL_RUNNING, KERNEL_ACCEPTS, OKAY]) => (ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, OKAY),
            EXIT_NOT_STARTED => (ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, last),
            EXIT_JUDGED when said.Count == 1 => Judged(last, printed),
            _ => Crashed(last)
        };
    }

    #endregion

    #region Tools

    /// <summary>Exit 1 with one error line: a refusal it knows, the kernel's rejection, a proof or a challenge's export that lacks a constant, or a crash.</summary>
    private static (string Execution, string Outcome, string Message) Judged(string line, List<string> printed)
    {
        if (line == KERNEL_EXITED)
        {
            return printed.SequenceEqual([KERNEL_RUNNING, KERNEL_REJECTS])
                ? (ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, line)
                : Crashed(line);
        }

        // The statement check and the axiom check come before any kernel: nothing is printed then.
        if (printed.Count > 0)
            return Crashed(line);

        foreach (var (opening, outcome) in REFUSALS)
        {
            if (Names(line, opening))
                return (ProofResultWords.COMPLETED, outcome, line);
        }

        if (Names(line, PROOF_LACKS))
            return (ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, line);

        return CHALLENGE_LACKS.Any(opening => Names(line, opening))
            ? (ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, line)
            : Crashed(line);
    }

    /// <summary>Whether a line is the opening followed by a name and its closing quote, and nothing after.</summary>
    private static bool Names(string line, string opening)
    {
        return line.Length > opening.Length + 1 && line.StartsWith(opening, StringComparison.Ordinal) && line[^1] == QUOTE;
    }

    /// <summary>The lines that are not blank, each without the carriage return a Windows program ends it with.</summary>
    private static IEnumerable<string> Lines(IEnumerable<string> lines)
    {
        return lines.Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0);
    }

    private static (string Execution, string Outcome, string Message) Crashed(string line)
    {
        return (ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, line);
    }

    #endregion
}
