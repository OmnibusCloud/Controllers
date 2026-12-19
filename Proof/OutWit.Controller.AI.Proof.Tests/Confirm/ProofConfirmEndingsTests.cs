using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Confirm;

/// <summary>
/// The table of the comparator's endings, pinned to its version: each real ending the drills of
/// the build server recorded (<c>Confirm/Fixtures</c>) is read as its drill says; our record of a
/// cap or a cancel decides whatever the program said; a signal or an exception code is a crash;
/// exit 2 and a challenge's export that lacks a constant are the setup's or the package's matter;
/// and every ending the table does not name, one line more or less among them, is a crash, never a
/// rejection.
/// </summary>
[TestFixture]
public sealed class ProofConfirmEndingsTests
{
    #region Constants

    private const string WARNING = ProofConfirmEndings.NO_SANDBOX;

    #endregion

    #region Fixture Tests

    [TestCase("accepted", ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)]
    [TestCase("statement", ProofResultWords.COMPLETED, ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("constant", ProofResultWords.COMPLETED, ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("missing", ProofResultWords.COMPLETED, ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("axiom", ProofResultWords.COMPLETED, ProofResultWords.AXIOMS_REFUSED)]
    [TestCase("native", ProofResultWords.COMPLETED, ProofResultWords.AXIOMS_REFUSED)]
    [TestCase("kernel", ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED)]
    [TestCase("policy", ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)]
    [TestCase("native-named", ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)]
    [TestCase("primitive", ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)]
    [TestCase("tools", ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)]
    [TestCase("truncated", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)]
    [TestCase("kind", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)]
    [TestCase("no-theorem", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)]
    [TestCase("dependency", ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, TestName = "{m}(an export without a constant only its proof uses, which no exporter makes)")]
    [TestCase("part", ProofResultWords.COMPLETED, ProofResultWords.STATEMENT_MISMATCH)]
    public void EveryRealEndingIsReadAsItsDrillSaysTest(string name, string execution, string outcome)
    {
        var fixture = ProofConfirmFixture.Read(name);

        var (gotExecution, gotOutcome, message) = ProofConfirmEndings.Classify(fixture.Process, fixture.Output);

        Assert.Multiple(() =>
        {
            Assert.That(gotExecution, Is.EqualTo(execution));
            Assert.That(gotOutcome, Is.EqualTo(outcome));
            Assert.That(message, Is.Not.Empty, "the line that decided is kept");
        });
    }

    [Test]
    public void EveryRowOfTheTableIsARealEndingTest()
    {
        // Every message the table reads is one the comparator wrote in a drill: the opening of a
        // refusal, of a challenge's export that lacks a constant, the kernel's, the acceptance's.
        var said = ProofConfirmFixture.NAMES.Select(ProofConfirmFixture.Read).SelectMany(fixture => fixture.Output.Concat(fixture.Errors.Split('\n'))).ToList();
        string[] lines =
        [
            ProofConfirmEndings.NO_SANDBOX, ProofConfirmEndings.KERNEL_RUNNING, ProofConfirmEndings.KERNEL_ACCEPTS, ProofConfirmEndings.KERNEL_REJECTS,
            ProofConfirmEndings.KERNEL_EXITED, ProofConfirmEndings.OKAY
        ];

        Assert.Multiple(() =>
        {
            foreach (var line in lines)
                Assert.That(said, Does.Contain(line));

            foreach (var opening in ProofConfirmEndings.REFUSALS.Select(row => row.Opening).Concat(ProofConfirmEndings.CHALLENGE_LACKS).Append(ProofConfirmEndings.PROOF_LACKS))
                Assert.That(said, Has.Some.StartsWith(opening));

            Assert.That(ProofConfirmFixture.Read("tools").ExitCode, Is.EqualTo(2), "a program that could not start its work");
        });
    }

    [Test]
    public void WindowsLineEndsAreReadAsLinesTest()
    {
        var fixture = ProofConfirmFixture.Read("kernel");
        var process = new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 1, ErrorTail = fixture.Errors.Replace("\n", "\r\n") + "\r\n" };

        Assert.That(ProofConfirmEndings.Classify(process, [.. fixture.Output.Select(line => line + "\r")]).Outcome, Is.EqualTo(ProofResultWords.KERNEL_REJECTED));
    }

    #endregion

    #region Ending Tests

    [Test]
    public void OurCapsAndACancelDecideWhateverTheProgramSaidTest()
    {
        var accepted = ProofConfirmFixture.Read("accepted");

        Assert.Multiple(() =>
        {
            Assert.That(Classify(ProofProcessEnding.TimedOut, 0, accepted), Is.EqualTo((ProofResultWords.TIMEOUT, ProofResultWords.UNDETERMINED)));
            Assert.That(Classify(ProofProcessEnding.MemoryCapped, 0, accepted), Is.EqualTo((ProofResultWords.MEMORY_CAP, ProofResultWords.UNDETERMINED)));
            Assert.That(Classify(ProofProcessEnding.Cancelled, 0, accepted), Is.EqualTo((ProofResultWords.CANCELLED, ProofResultWords.UNDETERMINED)));
        });
    }

    [Test]
    public void ASignalOrAnExceptionCodeIsACrashTest()
    {
        var kernel = ProofConfirmFixture.Read("kernel");

        Assert.Multiple(() =>
        {
            Assert.That(Classify(ProofProcessEnding.Signaled, null, kernel), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)));
            Assert.That(Classify(ProofProcessEnding.Exited, unchecked((int)0xC00000FD), kernel), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)), "a stack overflow on Windows");
            Assert.That(Classify(ProofProcessEnding.Exited, 134, kernel), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)));
        });
    }

    [Test]
    public void ProgramsThatCannotStartOrAChallengeThatLacksAConstantAreUnsupportedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Words(new ProofProcessResult { Ending = ProofProcessEnding.NotStarted, StartError = "no such file" }, []), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)));
            Assert.That(Words(Exit(2, "error: `lake comparator` needs `git` on PATH to build inside the sandbox"), []), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)));
            Assert.That(Words(Exit(1, "error: Const not found in challenge 'Nat.add'"), []), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)), "a primitive, as the comparator's loop writes it");
            Assert.That(Words(Exit(1, "error: Const not found in challenge: 'Classical.choice'"), []), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)));
        });
    }

    [Test]
    public void EachRefusalBeforeTheKernelIsReadByItsLineTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Words(Exit(1, "error: Const does not match between challenge and target 'Nat.card'"), []).Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH));
            Assert.That(Words(Exit(1, "error: Challenge and solution theorem statement do not match: 't'"), []).Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH));
            Assert.That(Words(Exit(1, "error: Const not found in solution: 't'"), []).Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH));
            Assert.That(Words(Exit(1, "error: Const not found in solution 't'"), []).Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH), "its other form, without the colon");
            Assert.That(Words(Exit(1, "error: Constant not found in solution 'Classical.em'"), []), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED)),
                "a constant only the proof uses: no exporter leaves it out");
            Assert.That(Words(Exit(1, "error: Illegal axiom detected: 'sorryAx'"), []).Outcome, Is.EqualTo(ProofResultWords.AXIOMS_REFUSED));
        });
    }

    [Test]
    public void AnEndingTheTableDoesNotNameIsNeverARejectionTest()
    {
        string[] rejected = [ProofConfirmEndings.KERNEL_RUNNING, ProofConfirmEndings.KERNEL_REJECTS];
        string[] accepted = [ProofConfirmEndings.KERNEL_RUNNING, ProofConfirmEndings.KERNEL_ACCEPTS, ProofConfirmEndings.OKAY];

        var crashes = new (string Case, ProofProcessResult Process, string[] Output)[]
        {
            ("another message", Exit(1, "error: Solution constant is not a theorem: 't'"), []),
            ("a missing dependency after a kernel ran", Exit(1, "error: Constant not found in solution 'x'"), rejected),
            ("another exit of the kernel", Exit(1, "error: Lean default exited with 134"), rejected),
            ("the kernel's rejection without its line", Exit(1, ProofConfirmEndings.KERNEL_EXITED), [ProofConfirmEndings.KERNEL_RUNNING]),
            ("the kernel's exit after its acceptance", Exit(1, ProofConfirmEndings.KERNEL_EXITED), [ProofConfirmEndings.KERNEL_RUNNING, ProofConfirmEndings.KERNEL_ACCEPTS]),
            ("an exception the checker did not catch", Exit(1, "uncaught exception: out of memory", ProofConfirmEndings.KERNEL_EXITED), rejected),
            ("a refusal after a kernel ran", Exit(1, "error: Illegal axiom detected: 'x'"), rejected),
            ("a refusal without its closing quote", Exit(1, "error: Illegal axiom detected: 'x"), []),
            ("a refusal of no name", Exit(1, "error: Illegal axiom detected: '"), []),
            ("two error lines", Exit(1, "error: Illegal axiom detected: 'x'", "error: Illegal axiom detected: 'y'"), []),
            ("no error line", Exit(1), []),
            ("another exit", Exit(3, "error: Illegal axiom detected: 'x'"), []),
            ("an acceptance without its last line", Exit(0), [ProofConfirmEndings.KERNEL_RUNNING, ProofConfirmEndings.KERNEL_ACCEPTS]),
            ("an acceptance with a line more", Exit(0), [.. accepted, "and more"]),
            ("an acceptance with an error line", Exit(0, "error: Illegal axiom detected: 'x'"), accepted)
        };

        Assert.Multiple(() =>
        {
            foreach (var (name, process, output) in crashes)
                Assert.That(Words(process, output), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)), name);
        });
    }

    [Test]
    public void OutputThatCouldNotBeReadIsACrashTest()
    {
        var accepted = ProofConfirmFixture.Read("accepted");
        var dropped = new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 0, ErrorTail = accepted.Errors, OutputDropped = 10 };

        Assert.Multiple(() =>
        {
            Assert.That(ProofConfirmEndings.Classify(accepted.Process, accepted.Output, unreadable: 1).Execution, Is.EqualTo(ProofResultWords.CRASHED));
            Assert.That(ProofConfirmEndings.Classify(dropped, accepted.Output).Execution, Is.EqualTo(ProofResultWords.CRASHED));
            Assert.That(ProofConfirmEndings.Classify(accepted.Process, accepted.Output).Outcome, Is.EqualTo(ProofResultWords.ACCEPTED), "the honest shape");
        });
    }

    #endregion

    #region Tools

    private static ProofProcessResult Exit(int code, params string[] errors)
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = code, ErrorTail = string.Join('\n', [WARNING, .. errors]) + "\n" };
    }

    private static (string Execution, string Outcome) Words(ProofProcessResult process, IReadOnlyList<string> output)
    {
        var (execution, outcome, _) = ProofConfirmEndings.Classify(process, output);
        return (execution, outcome);
    }

    private static (string Execution, string Outcome) Classify(ProofProcessEnding ending, int? exit, ProofConfirmFixture fixture)
    {
        return Words(new ProofProcessResult { Ending = ending, ExitCode = exit, ErrorTail = fixture.Errors }, fixture.Output);
    }

    #endregion
}
