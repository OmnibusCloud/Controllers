using System.Text.Json;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Statement;

/// <summary>
/// How an ending of the program of the statement check maps to an execution and an outcome: the program's own
/// line of JSON and its exit code, and for a refusal the comparator's message, read by the table the comparator's
/// endings are read by (<see cref="ProofConfirmEndings.REFUSALS"/>), since it is the same function that wrote it.
/// <para>
/// Our own record of a cap or a cancel decides first, whatever the program said; a signal is a crash. Then: exit 0
/// with one line that says <c>passed</c>, names the comparator's function, ran no kernel and lists the axioms is a
/// pass; exit 1 with one line that says <c>refused</c> and a message the table classifies is that refusal; exit 2
/// (it could not judge) and a constant the challenge's export lacks are a matter of the node or of the package, not
/// of the proof. Anything else is a crash: an ending the controller does not know is never a refusal. A refusal's
/// message is kept as <c>lake comparator</c> prints it, with the <c>error: </c> it puts before an error.
/// </para>
/// </summary>
internal static class ProofStatementCheckEndings
{
    #region Constants

    /// <summary>What <c>lake comparator</c> puts before the message of an error it ends with.</summary>
    public const string ERROR = "error: ";

    private const string PASSED = "passed";
    private const string REFUSED = "refused";
    private const string COULD_NOT_RUN = "could_not_run";
    private const int EXIT_PASSED = 0;
    private const int EXIT_REFUSED = 1;
    private const int EXIT_NOT_RUN = 2;
    private const int MAX_DEPTH = 4;

    #endregion

    #region Functions

    /// <summary>
    /// Classifies one ending of the program.
    /// </summary>
    /// <param name="process">How its tree ended.</param>
    /// <param name="output">What it printed, line for line.</param>
    /// <param name="unreadable">How many lines could not be kept.</param>
    /// <returns>The execution, the outcome, the message, and the axioms of a pass.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static (string Execution, string Outcome, string Message, IReadOnlyList<string>? Axioms) Classify(ProofProcessResult process, IReadOnlyList<string> output, long unreadable = 0)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(output);

        switch (process.Ending)
        {
            case ProofProcessEnding.NotStarted:
                return Ended(ProofResultWords.UNSUPPORTED, process.StartError);
            case ProofProcessEnding.Cancelled:
                return Ended(ProofResultWords.CANCELLED, "");
            case ProofProcessEnding.TimedOut:
                return Ended(ProofResultWords.TIMEOUT, "");
            case ProofProcessEnding.MemoryCapped:
                return Ended(ProofResultWords.MEMORY_CAP, "");
            case ProofProcessEnding.Signaled:
                return Ended(ProofResultWords.CRASHED, Last(process.ErrorTail));
        }

        var lines = output.Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0).ToList();
        if (unreadable > 0 || process.OutputDropped > 0 || lines.Count != 1 || Read(lines[0]) is not { } said)
            return Ended(ProofResultWords.CRASHED, Last(process.ErrorTail));

        return (process.ExitCode, said.Verdict) switch
        {
            (EXIT_PASSED, PASSED) when said.Axioms is { } axioms => (ProofResultWords.COMPLETED, ProofRunWords.PASSED, "", ProofAxioms.Canonical(axioms)),
            (EXIT_REFUSED, REFUSED) => Refused(ERROR + said.Message),
            (EXIT_NOT_RUN, COULD_NOT_RUN) => Ended(ProofResultWords.UNSUPPORTED, ERROR + said.Message),
            _ => Ended(ProofResultWords.CRASHED, said.Message)
        };
    }

    #endregion

    #region Tools

    /// <summary>A refusal: one the comparator's table knows, a challenge's export that lacks a constant, or a crash.</summary>
    private static (string Execution, string Outcome, string Message, IReadOnlyList<string>? Axioms) Refused(string line)
    {
        foreach (var (opening, outcome) in ProofConfirmEndings.REFUSALS)
        {
            if (Names(line, opening))
                return (ProofResultWords.COMPLETED, outcome, line, null);
        }

        return ProofConfirmEndings.CHALLENGE_LACKS.Any(opening => Names(line, opening))
            ? Ended(ProofResultWords.UNSUPPORTED, line)
            : Ended(ProofResultWords.CRASHED, line);
    }

    /// <summary>The program's line, when it is its own: one object that names the comparator's function, says no kernel ran, and gives a verdict.</summary>
    private static (string Verdict, string Message, IReadOnlyList<string>? Axioms)? Read(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = MAX_DEPTH });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || Text(root, "function") != ProofDocumentWords.CHECK_FUNCTION
                || Text(root, "kernel") != ProofRunWords.NOT_RUN
                || Text(root, "verdict") is not { } verdict)
                return null;

            IReadOnlyList<string>? axioms = null;
            if (root.TryGetProperty("axioms_used", out var used))
            {
                if (used.ValueKind != JsonValueKind.Array || used.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
                    return null;

                axioms = [.. used.EnumerateArray().Select(item => item.GetString()!)];
            }

            return (verdict, Text(root, "message") ?? "", axioms);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>Whether a line is the opening followed by a name and its closing quote, and nothing after.</summary>
    private static bool Names(string line, string opening)
    {
        return line.Length > opening.Length + 1 && line.StartsWith(opening, StringComparison.Ordinal) && line[^1] == '\'';
    }

    /// <summary>The last line that is not blank of what a program wrote on its standard error.</summary>
    private static string Last(string tail)
    {
        return tail.Split('\n').Select(line => line.TrimEnd('\r')).LastOrDefault(line => line.Trim().Length > 0) ?? "";
    }

    private static (string Execution, string Outcome, string Message, IReadOnlyList<string>? Axioms) Ended(string execution, string message)
    {
        return (execution, ProofResultWords.UNDETERMINED, message, null);
    }

    #endregion
}
