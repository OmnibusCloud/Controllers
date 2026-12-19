using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Statement;

namespace OutWit.Controller.AI.Proof.Tests.Statement;

/// <summary>
/// Every ending of the program of the statement check, as the controller reads it: a pass with its axioms, each of the
/// comparator's refusals with its message as <c>lake comparator</c> prints it, a run that could not judge, a challenge's
/// export that lacks a constant, our caps and a cancel, and every ending the table does not name, which is a crash and
/// never a refusal.
/// </summary>
[TestFixture]
public sealed class ProofStatementCheckEndingsTests
{
    #region Ending Tests

    [Test]
    public void APassIsReadWithItsAxiomsSortedTest()
    {
        var (execution, outcome, message, axioms) = Classify(0, Line("passed", axioms: ["propext", "Quot.sound", "Classical.choice"]));

        Assert.That((execution, outcome, message, axioms), Is.EqualTo((ProofResultWords.COMPLETED, ProofRunWords.PASSED, "", (IReadOnlyList<string>?)new[] { "Classical.choice", "Quot.sound", "propext" })));
    }

    [TestCase("Challenge and solution theorem statement do not match: 'Marton.pfr_conjecture'", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("Const does not match between challenge and target 'partialFourierSum'", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("Const not found in solution: 'classical_carleson_theorem'", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("Const not found in solution 'Marton.Nat.card'", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("Illegal axiom detected: 'sorryAx'", ProofResultWords.AXIOMS_REFUSED)]
    [TestCase("Illegal axiom detected: 'Marton.pfr_extra'", ProofResultWords.AXIOMS_REFUSED)]
    public void ARefusalIsTheComparatorsWithItsMessageTest(string said, string outcome)
    {
        var ending = Classify(1, Line("refused", message: said));

        Assert.That((ending.Execution, ending.Outcome, ending.Message, ending.Axioms), Is.EqualTo((ProofResultWords.COMPLETED, outcome, "error: " + said, (IReadOnlyList<string>?)null)));
    }

    [TestCase(1, "refused", "Const not found in challenge: 'eagerReduce'", ProofResultWords.UNSUPPORTED)]
    [TestCase(1, "refused", "Const not found in challenge 'String.ofList'", ProofResultWords.UNSUPPORTED)]
    [TestCase(2, "could_not_run", "--config: 'comparator.json' does not exist", ProofResultWords.UNSUPPORTED)]
    [TestCase(1, "refused", "Solution constant is not a theorem: 'Marton.pfr_conjecture'", ProofResultWords.CRASHED)]
    [TestCase(1, "refused", "a message the table does not name", ProofResultWords.CRASHED)]
    [TestCase(0, "refused", "Illegal axiom detected: 'sorryAx'", ProofResultWords.CRASHED)]
    [TestCase(1, "passed", "", ProofResultWords.CRASHED)]
    [TestCase(3, "refused", "Illegal axiom detected: 'sorryAx'", ProofResultWords.CRASHED)]
    public void AnEndingTheTableDoesNotTakeAsARefusalIsNoneTest(int exit, string verdict, string said, string execution)
    {
        var ending = Classify(exit, Line(verdict, message: said));

        Assert.That((ending.Execution, ending.Outcome), Is.EqualTo((execution, ProofResultWords.UNDETERMINED)));
    }

    [TestCase("a pass that lists no axioms")]
    [TestCase("a pass whose axioms are not names")]
    [TestCase("a line of another function")]
    [TestCase("a line that ran a kernel")]
    [TestCase("two lines")]
    [TestCase("no line")]
    [TestCase("a line that is no JSON")]
    [TestCase("a line cut short")]
    public void ALineThatIsNotTheProgramsOwnIsACrashTest(string broken)
    {
        string[] output = broken switch
        {
            "a pass that lists no axioms" => [Line("passed")],
            "a pass whose axioms are not names" => [Line("passed").Replace("\"verdict\"", "\"axioms_used\":[1,2],\"verdict\"", StringComparison.Ordinal)],
            "a line of another function" => [Line("passed", axioms: ["propext"]).Replace(ProofDocumentWords.CHECK_FUNCTION, "Lake.Check.verifyMatch", StringComparison.Ordinal)],
            "a line that ran a kernel" => [Line("passed", axioms: ["propext"]).Replace("\"not_run\"", "\"run\"", StringComparison.Ordinal)],
            "two lines" => [Line("passed", axioms: ["propext"]), Line("passed", axioms: ["propext"])],
            "no line" => [],
            "a line that is no JSON" => ["Your solution is okay!"],
            _ => [Line("passed", axioms: ["propext"])[..40]]
        };

        var ending = ProofStatementCheckEndings.Classify(Exited(0), output);

        Assert.That((ending.Execution, ending.Outcome, ending.Axioms), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, (IReadOnlyList<string>?)null)));
    }

    [TestCase(nameof(ProofProcessEnding.TimedOut), ProofResultWords.TIMEOUT)]
    [TestCase(nameof(ProofProcessEnding.MemoryCapped), ProofResultWords.MEMORY_CAP)]
    [TestCase(nameof(ProofProcessEnding.Cancelled), ProofResultWords.CANCELLED)]
    [TestCase(nameof(ProofProcessEnding.Signaled), ProofResultWords.CRASHED)]
    [TestCase(nameof(ProofProcessEnding.NotStarted), ProofResultWords.UNSUPPORTED)]
    public void OurOwnRecordDecidesWhateverTheProgramSaidTest(string ending, string execution)
    {
        var process = new ProofProcessResult { Ending = Enum.Parse<ProofProcessEnding>(ending), ExitCode = 0, Signal = 9 };

        var read = ProofStatementCheckEndings.Classify(process, [Line("passed", axioms: ["propext"])]);

        Assert.That((read.Execution, read.Outcome), Is.EqualTo((execution, ProofResultWords.UNDETERMINED)));
    }

    [Test]
    public void ALineThatCouldNotBeKeptIsACrashTest()
    {
        var read = ProofStatementCheckEndings.Classify(Exited(0), [Line("passed", axioms: ["propext"])], unreadable: 1);

        Assert.That(read.Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    #endregion

    #region Tools

    private static (string Execution, string Outcome, string Message, IReadOnlyList<string>? Axioms) Classify(int exit, string line)
    {
        return ProofStatementCheckEndings.Classify(Exited(exit), [line]);
    }

    private static ProofProcessResult Exited(int exit)
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = exit };
    }

    /// <summary>A line as the program prints it.</summary>
    private static string Line(string verdict, string? message = null, string[]? axioms = null)
    {
        var fields = new Dictionary<string, object>
        {
            ["tool"] = "proofstatementcheck",
            ["function"] = ProofDocumentWords.CHECK_FUNCTION,
            ["lean"] = "4.36.0",
            ["lean_githash"] = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9",
            ["kernel"] = ProofRunWords.NOT_RUN,
            ["verdict"] = verdict
        };
        if (message != null)
            fields["message"] = message;

        if (axioms != null)
            fields["axioms_used"] = axioms;

        return JsonSerializer.Serialize(fields);
    }

    #endregion
}
