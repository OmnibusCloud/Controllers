using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// The table of nanoda's endings, row by row, on endings written as nanoda writes them: our record of
/// a cap or a cancel decides whatever it said; a signal, an exception code of Windows and a stack that
/// overflowed are crashes; exit 0 is an acceptance; exit 101 whose checking threads panicked with the
/// pinned rejections is the kernel's rejection, and any other panic a crash, never a rejection; exit 1
/// with nanoda's own error line is the node's matter. Both forms of a Rust panic are read.
/// </summary>
[TestFixture]
public sealed class ProofKernelEndingsTests
{
    #region Constants

    // As nanoda 0.4.17 writes them: the thread's name, the number the system gave it, the place, the message.
    private const string DEF_EQ = "thread 'thread_2' (12316) panicked at src/tc.rs:955:71:\nassertion failed: self.def_eq(u, v)\nnote: run with `RUST_BACKTRACE=1` environment variable to display a backtrace\n";
    private const string NOT_FOUND = "thread 'thread_0' (12321) panicked at src/tc.rs:230:13:\ndeclaration not found in infer_const, Classical.choice\nnote: run with `RUST_BACKTRACE=1` environment variable to display a backtrace\n";
    private const string JOIN = "thread 'main' (12318) panicked at src/tc.rs:173:26:\nA thread in `check_all_declars` panicked while being joined: Any { .. }\n";
    private const string UNWRAP = "thread 'main' (12334) panicked at src/util.rs:941:96:\ncalled `Result::unwrap()` on an `Err` value: Error(\"invalid type: string \\\"four\\\", expected usize\", line: 1, column: 116)\n";
    private const string OVERFLOW = "\nthread 'thread_1' (12329) has overflowed its stack\nfatal runtime error: stack overflow, aborting\n";

    #endregion

    #region Ending Tests

    [Test]
    public void AnExitOfZeroIsAnAcceptanceTest()
    {
        var (execution, outcome, _) = Classify(Exited(0, ""));

        Assert.That((execution, outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)));
    }

    [Test]
    public void AProofOfAnotherTypeIsTheKernelsRejectionTest()
    {
        var (execution, outcome, message) = Classify(Exited(101, DEF_EQ + JOIN));

        Assert.Multiple(() =>
        {
            Assert.That((execution, outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED)));
            Assert.That(message, Is.EqualTo("tc.rs:955: assertion failed: self.def_eq(u, v)"));
        });
    }

    [Test]
    public void AConstantTheKernelLacksIsItsRejectionTest()
    {
        var (_, outcome, message) = Classify(Exited(101, NOT_FOUND + JOIN));

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(ProofResultWords.KERNEL_REJECTED));
            Assert.That(message, Does.StartWith("tc.rs:230: declaration not found in infer_const"));
        });
    }

    [Test]
    public void RejectionsOfSeveralThreadsAreOneRejectionTest()
    {
        var (_, outcome, message) = Classify(Exited(101, DEF_EQ + NOT_FOUND + JOIN));

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(ProofResultWords.KERNEL_REJECTED));
            Assert.That(message, Does.StartWith("tc.rs:955"), "the first thread's panic is the message");
        });
    }

    [Test]
    public void AnotherPanicIsACrashNeverARejectionTest()
    {
        var (execution, outcome, message) = Classify(Exited(101, UNWRAP));

        Assert.Multiple(() =>
        {
            Assert.That((execution, outcome), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)));
            Assert.That(message, Does.StartWith("util.rs:941: called `Result::unwrap()`"));
        });
    }

    [Test]
    public void ARejectionsWordsAtAnotherPlaceAreACrashTest()
    {
        var moved = DEF_EQ.Replace("tc.rs:955", "tc.rs:956", StringComparison.Ordinal);

        Assert.That(Classify(Exited(101, moved + JOIN)).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [Test]
    public void ARejectionBesideAnotherPanicIsACrashTest()
    {
        var other = "thread 'thread_3' panicked at src/inductive.rs:12:9:\nexplicit panic\n";

        Assert.That(Classify(Exited(101, DEF_EQ + other + JOIN)).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [Test]
    public void TheJoinAloneIsACrashTest()
    {
        Assert.That(Classify(Exited(101, JOIN)).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [Test]
    public void AnExitOf101WithoutAPanicIsACrashTest()
    {
        Assert.That(Classify(Exited(101, "")).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [Test]
    public void AStackThatOverflowedIsACrashByASignalOrAnExceptionCodeTest()
    {
        var bySignal = Classify(new ProofProcessResult { Ending = ProofProcessEnding.Signaled, Signal = 6, ErrorTail = OVERFLOW });
        var byCode = Classify(Exited(unchecked((int)0xC00000FD), OVERFLOW));
        var withExit = Classify(Exited(134, OVERFLOW));

        Assert.Multiple(() =>
        {
            Assert.That((bySignal.Execution, bySignal.Outcome), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)));
            Assert.That(bySignal.Message, Is.EqualTo("thread 'thread_1' (12329) has overflowed its stack"));
            Assert.That(byCode.Execution, Is.EqualTo(ProofResultWords.CRASHED));
            Assert.That(withExit.Execution, Is.EqualTo(ProofResultWords.CRASHED));
        });
    }

    [Test]
    public void AnExceptionCodeIsACrashTest()
    {
        Assert.That(Classify(Exited(unchecked((int)0xC0000005), "")).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [Test]
    public void ARefusalBeforeTheCheckIsTheNodesMatterTest()
    {
        var (execution, outcome, message) = Classify(Exited(1, "Error: Failed to open export file: Os { code: 2, kind: NotFound }\n\nrun with `-h` or `--help` for help\n"));

        Assert.Multiple(() =>
        {
            Assert.That((execution, outcome), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED)));
            Assert.That(message, Does.StartWith("Error: Failed to open export file"));
        });
    }

    [Test]
    public void AnExitOfOneWithoutItsErrorLineIsACrashTest()
    {
        Assert.That(Classify(Exited(1, "something else\n")).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [Test]
    public void AnotherExitIsACrashTest()
    {
        Assert.That(Classify(Exited(3, "")).Execution, Is.EqualTo(ProofResultWords.CRASHED));
    }

    [TestCase(nameof(ProofProcessEnding.TimedOut), ProofResultWords.TIMEOUT)]
    [TestCase(nameof(ProofProcessEnding.MemoryCapped), ProofResultWords.MEMORY_CAP)]
    [TestCase(nameof(ProofProcessEnding.Cancelled), ProofResultWords.CANCELLED)]
    public void OurRecordDecidesWhateverTheProgramSaidTest(string ending, string execution)
    {
        var said = Classify(new ProofProcessResult { Ending = Enum.Parse<ProofProcessEnding>(ending), ExitCode = 101, ErrorTail = DEF_EQ + JOIN });

        Assert.That((said.Execution, said.Outcome), Is.EqualTo((execution, ProofResultWords.UNDETERMINED)));
    }

    [Test]
    public void AProgramThatDidNotStartIsTheNodesMatterTest()
    {
        var said = Classify(new ProofProcessResult { Ending = ProofProcessEnding.NotStarted, StartError = "the program was not started" });

        Assert.That((said.Execution, said.Outcome, said.Message), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, "the program was not started")));
    }

    #endregion

    #region Panic Tests

    [Test]
    public void BothFormsOfAPanicAreReadTest()
    {
        var lines = new[]
        {
            "thread 'thread_0' panicked at 'assertion failed: self.def_eq(u, v)', src/tc.rs:955:62",
            "thread 'thread_1' panicked at C:\\build\\nanoda\\src\\tc.rs:230:13:",
            "declaration not found in infer_const, \"x\"",
            "spread over a second line",
            "note: run with `RUST_BACKTRACE=1` environment variable to display a backtrace"
        };

        var panics = ProofKernelEndings.Panics(lines);

        Assert.That(panics, Is.EqualTo(new[]
        {
            ("thread_0", "tc.rs:955", "assertion failed: self.def_eq(u, v)"),
            ("thread_1", "tc.rs:230", "declaration not found in infer_const, \"x\" spread over a second line")
        }));
    }

    [Test]
    public void TheThreadsNumberBesideItsNameIsLeftOutTest()
    {
        var lines = new[]
        {
            "thread 'thread_3' (12324) panicked at src/tc.rs:230:13:",
            "declaration not found in infer_const, propext",
            "note: run with `RUST_BACKTRACE=1` environment variable to display a backtrace",
            "thread '<unnamed>' (7) panicked at 'boom', src/util.rs:9:1",
            "thread 'main' (12318) panicked at src/tc.rs:173:26:",
            "A thread in `check_all_declars` panicked while being joined: Any { .. }"
        };

        var panics = ProofKernelEndings.Panics(lines);

        Assert.That(panics, Is.EqualTo(new[]
        {
            ("thread_3", "tc.rs:230", "declaration not found in infer_const, propext"),
            ("<unnamed>", "util.rs:9", "boom"),
            ("main", "tc.rs:173", "A thread in `check_all_declars` panicked while being joined: Any { .. }")
        }));
    }

    [Test]
    public void ARejectionWithoutTheThreadsNumberIsStillOneTest()
    {
        const string written = "thread 'thread_0' panicked at src/tc.rs:955:71:\nassertion failed: self.def_eq(u, v)\n"
                               + "thread 'main' panicked at src/tc.rs:173:26:\nA thread in `check_all_declars` panicked while being joined: Any { .. }\n";

        var said = Classify(Exited(101, written));

        Assert.That((said.Execution, said.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED)));
    }

    [Test]
    public void EveryPinnedRejectionIsReadAsOneTest()
    {
        foreach (var (place, opening) in ProofKernelEndings.REJECTIONS)
        {
            var file = place[..place.IndexOf(':')];
            var line = place[(place.IndexOf(':') + 1)..];
            var said = Classify(Exited(101, $"thread 'thread_0' panicked at src/{file}:{line}:1:\n{opening} and more\n" + JOIN));
            Assert.That(said.Outcome, Is.EqualTo(ProofResultWords.KERNEL_REJECTED), place);
        }
    }

    #endregion

    #region Tools

    private static (string Execution, string Outcome, string Message) Classify(ProofProcessResult process)
    {
        return ProofKernelEndings.Classify(process, []);
    }

    private static ProofProcessResult Exited(int code, string errors)
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = code, ErrorTail = errors };
    }

    #endregion
}
