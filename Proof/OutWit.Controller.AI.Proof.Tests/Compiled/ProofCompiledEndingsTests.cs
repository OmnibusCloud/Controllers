using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// Every ending of the revision's exporter and of <c>leanchecker</c> on a project's compiled files, as the controller
/// reads it: an acceptance, the kernel's rejection, a file Lean cannot load (<c>load_error</c>, never a rejection), our
/// caps and a cancel, and every ending the table does not name, which is a crash and never a rejection.
/// </summary>
[TestFixture]
public sealed class ProofCompiledEndingsTests
{
    #region Constants

    private const string FOUND = "leanchecker found a problem in Pro.Main\n";

    private static readonly ProofCheckRoots ROOTS = ProofCheckRoots.Of("/job/files", ["/store/mathlib"], "/store/lean", ["/job/work"]);

    #endregion

    #region Checker Tests

    [TestCase(0, "", ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, "")]
    [TestCase(1, FOUND + "uncaught exception: while replaying declaration 'Pro.foo':\n(kernel) declaration type mismatch, 'Pro.foo' has type\n  True\nbut it is expected to have type\n  False",
        ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "")]
    [TestCase(1, FOUND + "uncaught exception: Invalid constructor Pro.T.mk", ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "")]
    [TestCase(1, FOUND + "uncaught exception: No such recursor Pro.T.rec", ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "")]
    [TestCase(1, FOUND + "uncaught exception: failed to read file '/job/files/Pro/Main.olean', invalid header", ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED,
        ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, FOUND + "uncaught exception: failed to read file '/job/files/Pro/Main.olean', incompatible header", ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED,
        ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, FOUND + "uncaught exception: object file '/job/files/Pro/Other.olean' of module Pro.Other does not exist", ProofResultWords.COMPLETED,
        ProofResultWords.UNDETERMINED, ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, "uncaught exception: unknown module prefix 'Pro'\n\nNo directory 'Pro' or file 'Pro.olean' in the search path entries:", ProofResultWords.COMPLETED,
        ProofResultWords.UNDETERMINED, ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, "uncaught exception: failed to read '/job/files/Pro/Main.olean': library required for closure relocation is not loaded", ProofResultWords.COMPLETED,
        ProofResultWords.UNDETERMINED, ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, FOUND + "uncaught exception: something the table does not name", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "")]
    [TestCase(1, "", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "")]
    [TestCase(2, FOUND + "uncaught exception: while replaying declaration 'Pro.foo':", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "")]
    [TestCase(-1073741819, "", ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "")]
    public void AnEndingOfTheCheckerIsReadByTheTableTest(int exit, string said, string execution, string outcome, string refusal)
    {
        var (gotExecution, gotOutcome, gotRefusal, message) = ProofCompiledEndings.Checker(Ended(exit, said), ROOTS);

        Assert.Multiple(() =>
        {
            Assert.That((gotExecution, gotOutcome, gotRefusal), Is.EqualTo((execution, outcome, refusal)));
            if (said.Contains(ProofLeanReadFailures.UNCAUGHT, StringComparison.Ordinal))
                Assert.That(message, Does.StartWith(ProofLeanReadFailures.UNCAUGHT));
        });
    }

    [TestCase("while replaying declaration '<<Pro.x', invalid header>>':|(kernel) declaration type mismatch")]
    [TestCase("while replaying declaration '<<Pro.x', incompatible header>>':|(kernel) declaration has metavariables")]
    [TestCase("while replaying declaration '<<failed to read file 'x', invalid header>>':|(kernel) unknown constant")]
    [TestCase("Invalid constructor <<Pro.T', invalid header>>.mk")]
    public void ARejectionWhoseNameHoldsTheWordsOfALoadFailureIsARejectionTest(string said)
    {
        // A name of Lean's in guillemets may hold any words; the lines of the message are given here joined by a bar.
        var message = said.Replace("<<", "\u00ab", StringComparison.Ordinal).Replace(">>", "\u00bb", StringComparison.Ordinal).Replace('|', '\n');

        var (execution, outcome, refusal, _) = ProofCompiledEndings.Checker(Ended(1, FOUND + ProofLeanReadFailures.UNCAUGHT + message), ROOTS);

        Assert.That((execution, outcome, refusal), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "")));
    }

    [TestCase(nameof(ProofProcessEnding.TimedOut), ProofResultWords.TIMEOUT)]
    [TestCase(nameof(ProofProcessEnding.MemoryCapped), ProofResultWords.MEMORY_CAP)]
    [TestCase(nameof(ProofProcessEnding.Cancelled), ProofResultWords.CANCELLED)]
    [TestCase(nameof(ProofProcessEnding.Signaled), ProofResultWords.CRASHED)]
    [TestCase(nameof(ProofProcessEnding.NotStarted), ProofResultWords.UNSUPPORTED)]
    public void OurOwnRecordDecidesWhateverTheProgramSaidTest(string ending, string execution)
    {
        var process = new ProofProcessResult { Ending = Enum.Parse<ProofProcessEnding>(ending), ExitCode = 1, Signal = 11, ErrorTail = FOUND + "uncaught exception: while replaying declaration 'x':" };

        Assert.Multiple(() =>
        {
            Assert.That(ProofCompiledEndings.Checker(process, ROOTS), Is.EqualTo((execution, ProofResultWords.UNDETERMINED, "", ProofCompiledEndings.Checker(process, ROOTS).Message)));
            Assert.That(ProofCompiledEndings.Exporter(process, ROOTS).Execution, Is.EqualTo(execution));
            Assert.That(ProofCompiledEndings.Exporter(process, ROOTS).Refusal, Is.Empty);
        });
    }

    #endregion

    #region Exporter Tests

    [TestCase(0, "", ProofResultWords.COMPLETED, "")]
    [TestCase(1, "uncaught exception: failed to read file '/job/files/Pro/Main.olean', invalid header", ProofResultWords.COMPLETED, ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, "uncaught exception: object file '/job/files/Pro.olean' of module Pro does not exist", ProofResultWords.COMPLETED, ProofCompiledEndings.LOAD_ERROR)]
    [TestCase(1, "uncaught exception: unknown constant 'Pro.foo'", ProofResultWords.CRASHED, "")]
    [TestCase(1, "INTERNAL PANIC: out of memory", ProofResultWords.CRASHED, "")]
    [TestCase(134, "", ProofResultWords.CRASHED, "")]
    public void AnEndingOfTheExporterIsReadByTheTableTest(int exit, string said, string execution, string refusal)
    {
        var (gotExecution, gotRefusal, _) = ProofCompiledEndings.Exporter(Ended(exit, said), ROOTS);

        Assert.That((gotExecution, gotRefusal), Is.EqualTo((execution, refusal)));
    }

    #endregion

    #region Machine Tests

    // A file of the library or of the toolchain that could not be read is the machine's want; a module the library has not is the project's matter.
    [TestCase("failed to read file '/store/mathlib/Mathlib/Order/Basic.olean.private'", true)]
    [TestCase("failed to read file '/store/lean/lib/lean/Init.olean', invalid header", true)]
    [TestCase("failed to open file '/store/mathlib/Mathlib.olean'", true)]
    [TestCase("object file '/store/mathlib/Mathlib/Not/There.olean' of module Mathlib.Not.There does not exist", false)]
    [TestCase("failed to read file '/job/files/Pro/Main.olean'", false)]
    [TestCase("failed to read file '/job/files/store/mathlib/Main.olean'", false)]
    public void AFileOfTheLibraryThatCannotBeReadIsNoAnswerTest(string said, bool ofTheMachine)
    {
        var ended = Ended(1, FOUND + ProofLeanReadFailures.UNCAUGHT + said);
        var expected = ofTheMachine ? (ProofResultWords.CRASHED, "") : (ProofResultWords.COMPLETED, ProofCompiledEndings.LOAD_ERROR);
        var checker = ProofCompiledEndings.Checker(ended, ROOTS);
        var exporter = ProofCompiledEndings.Exporter(ended, ROOTS);

        Assert.Multiple(() =>
        {
            Assert.That((checker.Execution, checker.Refusal), Is.EqualTo(expected), "the checker");
            Assert.That(checker.Outcome, Is.EqualTo(ProofResultWords.UNDETERMINED), "never a rejection");
            Assert.That((exporter.Execution, exporter.Refusal), Is.EqualTo(expected), "the exporter");
        });
    }

    #endregion

    #region Tools

    private static ProofProcessResult Ended(int exit, string said)
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = exit, ErrorTail = said };
    }

    #endregion
}
