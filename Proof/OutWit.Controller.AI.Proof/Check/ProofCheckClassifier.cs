using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// Reads one item's run through Lean into a verdict and an execution.
/// <para>
/// First how the process ended: a cap or a cancel that acted (the runner's own record) is the
/// execution, and there is no verdict; so is a crash, an exit code Lean does not give for a text,
/// an exit code that does not fit Lean's errors, and output that cannot be read. A cap that passed
/// while the process still imported the profile is the machine's, and says so in the cause.
/// </para>
/// <para>
/// Then the report. It is the one information message at the place of the report command (the
/// first column of its line): the solution's messages stand on the solution's lines, since Lean
/// places a message by the syntax it is about. One such message is read as the report; it must
/// be of the report's form and repeat the nonce the item was given (a fresh process in its
/// environment, a pooled process in a file written before each item), which no line of the text
/// holds. Two or more, or one that is no report of this item, leave the item without a verdict.
/// </para>
/// <para>
/// A pooled process's answer has no ending of its own: it is read from the report on, by the
/// same rules (<see cref="ClassifyAnswer"/>).
/// </para>
/// <para>
/// Then the errors, each placed in a part of the text by its line: an error on an import line
/// means the environment did not load (when there is no report); an error on the item's
/// namespace lines or in the challenge is <c>challenge_error</c>; an error about the solution is
/// <c>budget</c> when one of them says the budget was reached, else <c>rejected</c>. Without
/// errors the report decides: no constant is <c>rejected</c>, <c>sorryAx</c> is
/// <c>incomplete</c>, an axiom outside the permitted ones is <c>axioms_refused</c> (native when
/// every refused axiom stands for a native evaluation, else custom), another kind or another
/// type is <c>statement_mismatch</c>, and the rest is <c>accepted</c>. Without a report (Lean
/// stops a file after the errors it may report, <see cref="ProofLeanRun"/>) the errors alone decide, and with none
/// there is no verdict.
/// </para>
/// </summary>
internal static class ProofCheckClassifier
{
    #region Constants

    private const string SORRY = "sorryAx";

    #endregion

    #region Functions

    /// <summary>
    /// Classifies one run.
    /// </summary>
    /// <param name="item">The item that was run.</param>
    /// <param name="process">How the process ended.</param>
    /// <param name="output">What Lean said.</param>
    /// <param name="nonce">The nonce the process was given.</param>
    /// <returns>The verdict and the execution, with what led to them.</returns>
    public static ProofCheckResult Classify(ProofLeanItem item, ProofProcessResult process, ProofLeanOutput output, string nonce)
    {
        var ending = Ending(process, output);
        return ending != null
            ? Result(item, process, ending.Value.Execution, ProofCheckVerdict.Undetermined, ending.Value.Cause)
            : Read(item, process, output, nonce);
    }

    /// <summary>
    /// Classifies what a pooled process answered about one item: Lean's messages about the item's
    /// text, mapped into Lean's own words and places, read by the same rules as those of a fresh
    /// process. A pooled process does not end with the item, so there is no exit code to hold to
    /// the errors: an answer whose messages could not all be read has no verdict, and the rest
    /// is the same as for a fresh process.
    /// </summary>
    /// <param name="item">The item that was asked.</param>
    /// <param name="answer">What the answer cost: its seconds, the process's memory after it; no ending of its own.</param>
    /// <param name="output">What Lean said about the item.</param>
    /// <param name="nonce">The nonce the item was given.</param>
    /// <returns>The verdict and the execution, with what led to them.</returns>
    public static ProofCheckResult ClassifyAnswer(ProofLeanItem item, ProofProcessResult answer, ProofLeanOutput output, string nonce)
    {
        return output.Unreadable > 0 || output.OverlongLines > 0
            ? Result(item, answer, ProofCheckExecution.Crashed, ProofCheckVerdict.Undetermined, ProofCheckCause.OutputUnreadable)
            : Read(item, answer, output, nonce);
    }

    /// <summary>
    /// The part of an item's text a line stands in.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="line">The line (the first is 1).</param>
    /// <returns>The part.</returns>
    public static ProofCheckPart Place(ProofLeanItem item, int line)
    {
        var text = item.Assembly;
        if (line >= 1 && line <= item.ImportLines)
            return ProofCheckPart.Imports;

        if (line > item.ImportLines && line <= text.Header.Last)
            return ProofCheckPart.Item;

        // The challenge's namespace and measuring command stand before it, the end of its namespace after it.
        if (line > text.Header.Last && line <= text.Challenge.Last + 1)
            return ProofCheckPart.Challenge;

        // The solution's measuring command stands on the line after the challenge's namespace ends.
        if (line > text.Challenge.Last + 1 && line <= text.Solution.Last)
            return ProofCheckPart.Solution;

        return line == text.Report.First ? ProofCheckPart.Report : ProofCheckPart.Outside;
    }

    #endregion

    #region Tools

    /// <summary>The verdict of what Lean said about an item whose run gave something to read: the report, then the errors by part.</summary>
    private static ProofCheckResult Read(ProofLeanItem item, ProofProcessResult process, ProofLeanOutput output, string nonce)
    {
        if (output.Candidates > 1)
            return Result(item, process, ProofCheckExecution.Crashed, ProofCheckVerdict.Undetermined, ProofCheckCause.ReportDuplicated);

        var report = output.Candidates == 1 ? ProofLeanReport.Parse(output.ReportTexts[0]) : null;
        if (output.Candidates == 1 && (report == null || !string.Equals(report.Nonce, nonce, StringComparison.Ordinal)))
            return Result(item, process, ProofCheckExecution.Crashed, ProofCheckVerdict.Undetermined, ProofCheckCause.ReportInvalid);

        var parts = output.ErrorMessages.Select(message => (Message: message, Part: Place(item, message.Line))).ToList();
        var imports = parts.Where(entry => entry.Part == ProofCheckPart.Imports).Select(entry => entry.Message).ToList();
        var challenge = parts.Where(entry => entry.Part is ProofCheckPart.Item or ProofCheckPart.Challenge).Select(entry => entry.Message).ToList();
        var solution = parts.Where(entry => entry.Part is not (ProofCheckPart.Item or ProofCheckPart.Challenge)
            && (entry.Part != ProofCheckPart.Imports || report != null)).Select(entry => entry.Message).ToList();
        var unplaced = output.Errors - output.ErrorMessages.Count;
        var counts = (Solution: solution.Count + unplaced, Challenge: challenge.Count);

        if (report == null && imports.Count > 0)
            return Result(item, process, ProofCheckExecution.Crashed, ProofCheckVerdict.Undetermined, ProofCheckCause.ProfileNotLoaded, counts, first: imports[0]);

        if (challenge.Count > 0 || (report != null && report.ChallengeKind != ProofLeanReport.KIND_THEOREM))
            return Result(item, process, ProofCheckExecution.Completed, ProofCheckVerdict.ChallengeError, ProofCheckCause.None, counts, report, challenge.FirstOrDefault());

        if (solution.Count > 0 || unplaced > 0)
        {
            var verdict = solution.Any(message => message.IsBudget) ? ProofCheckVerdict.Budget : ProofCheckVerdict.Rejected;
            return Result(item, process, ProofCheckExecution.Completed, verdict, ProofCheckCause.None, counts, report, solution.FirstOrDefault());
        }

        if (report == null)
            return Result(item, process, ProofCheckExecution.Crashed, ProofCheckVerdict.Undetermined, ProofCheckCause.ReportMissing, counts);

        return Verdict(item, process, report, counts);
    }

    /// <summary>The execution of a run that has no verdict whatever Lean said: a cap, a cancel, a crash, output that cannot be read.</summary>
    private static (ProofCheckExecution Execution, ProofCheckCause Cause)? Ending(ProofProcessResult process, ProofLeanOutput output)
    {
        switch (process.Ending)
        {
            case ProofProcessEnding.NotStarted:
                return (ProofCheckExecution.Crashed, ProofCheckCause.NotStarted);
            case ProofProcessEnding.Cancelled:
                return (ProofCheckExecution.Cancelled, ProofCheckCause.None);
            case ProofProcessEnding.TimedOut:
                return (ProofCheckExecution.Timeout, ProofCheckCause.None);
            case ProofProcessEnding.Silent:
                return (ProofCheckExecution.Timeout, ProofCheckCause.ProfileNotLoaded);
            case ProofProcessEnding.MemoryCapped:
                return (ProofCheckExecution.MemoryCap, ProofCheckCause.None);
            case ProofProcessEnding.Signaled:
                return (ProofCheckExecution.Crashed, ProofCheckCause.Signal);
        }

        if (process.ExitCode is not (0 or 1) || (process.ExitCode == 1) != (output.Errors > 0))
            return (ProofCheckExecution.Crashed, ProofCheckCause.ExitUnexpected);

        if (output.Unreadable > 0 || output.OverlongLines > 0 || process.OutputDropped > 0)
            return (ProofCheckExecution.Crashed, ProofCheckCause.OutputUnreadable);

        return null;
    }

    /// <summary>The verdict of a run whose report came, and that has no error.</summary>
    private static ProofCheckResult Verdict(ProofLeanItem item, ProofProcessResult process, ProofLeanReport report, (int Solution, int Challenge) counts)
    {
        if (report.Kind == ProofLeanReport.KIND_MISSING)
            return Result(item, process, ProofCheckExecution.Completed, ProofCheckVerdict.Rejected, ProofCheckCause.None, counts, report);

        if (report.Axioms.Contains(SORRY, StringComparer.Ordinal))
            return Result(item, process, ProofCheckExecution.Completed, ProofCheckVerdict.Incomplete, ProofCheckCause.None, counts, report);

        var refused = report.Axioms.Where(axiom => !item.PermittedAxioms.Contains(axiom) && !(item.AllowNative && report.NativeAxioms.Contains(axiom, StringComparer.Ordinal))).ToList();
        if (refused.Count > 0)
        {
            var native = refused.All(axiom => report.NativeAxioms.Contains(axiom, StringComparer.Ordinal));
            return Result(item, process, ProofCheckExecution.Completed, ProofCheckVerdict.AxiomsRefused, ProofCheckCause.None, counts, report,
                refused: refused, axioms: native ? ProofCheckAxiomClass.Native : ProofCheckAxiomClass.Custom);
        }

        var verdict = report.Kind == ProofLeanReport.KIND_THEOREM && report.SameType ? ProofCheckVerdict.Accepted : ProofCheckVerdict.StatementMismatch;
        return Result(item, process, ProofCheckExecution.Completed, verdict, ProofCheckCause.None, counts, report);
    }

    private static ProofCheckResult Result(ProofLeanItem item, ProofProcessResult process, ProofCheckExecution execution, ProofCheckVerdict verdict,
        ProofCheckCause cause, (int Solution, int Challenge) counts = default, ProofLeanReport? report = null, ProofLeanMessage? first = null,
        IReadOnlyList<string>? refused = null, ProofCheckAxiomClass axioms = ProofCheckAxiomClass.None)
    {
        return new ProofCheckResult
        {
            Verdict = verdict,
            Execution = execution,
            Cause = cause,
            AxiomClass = axioms,
            ErrorKind = first == null ? ProofCheckErrorKind.None : ProofCheckErrorKinds.Of(first.Text),
            FirstError = first?.Text ?? "",
            FirstErrorLine = first?.Line ?? 0,
            FirstErrorColumn = first?.Column ?? 0,
            SolutionErrors = counts.Solution,
            ChallengeErrors = counts.Challenge,
            Axioms = report?.Axioms ?? [],
            RefusedAxioms = refused ?? [],
            SolutionHeartbeats = report?.SolutionHeartbeats,
            ChallengeHeartbeats = report?.ChallengeHeartbeats,
            TypeHash = report?.TypeHash,
            ValueHash = report?.ValueHash,
            Lean = report?.Lean ?? "",
            Name = report?.Name ?? "",
            Seconds = process.Seconds,
            PeakMemory = process.PeakMemory,
            ExitCode = process.ExitCode,
            Signal = process.Signal
        };
    }

    #endregion
}
