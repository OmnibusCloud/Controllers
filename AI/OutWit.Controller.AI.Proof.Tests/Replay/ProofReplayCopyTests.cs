using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// A copy's result for each ending, every member where the documents ask for it and null where they
/// say it is: a node fault carries its code and nothing else; an input refused before any program has
/// the pre-check and no ending, time, peak, caps or sandbox; a program that ended by itself or by a
/// signal has its ending (the exit or the signal, never both) with the message normalised and cut to
/// 1,024 characters; a cap or a cancel of ours is no ending of the program's, though its time, peak and
/// caps are kept; a program that did not start has none of them.
/// </summary>
[TestFixture]
public sealed class ProofReplayCopyTests
{
    #region Constants

    private const string FOLDER = "/var/lib/node/temp/proof-verification-7";

    #endregion

    #region Shape Tests

    [Test]
    public void ANodeFaultCarriesItsCodeAndNothingElseTest()
    {
        var result = ProofReplayCopy.Fault(ProofResultWords.KERNEL, ProofTickets.New(), new ProofPackageException(ProofResultWords.MEMORY_INSUFFICIENT, "no room"));

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(result.FaultMessage, Is.EqualTo("no room"));
            Assert.That((result.Execution, result.Outcome, result.Sandbox), Is.EqualTo((ProofResultWords.UNAVAILABLE, ProofResultWords.UNDETERMINED, ProofResultWords.NONE)));
            Assert.That(new object?[] { result.Precheck, result.ExportSha256, result.ChallengeExportSha256, result.Ending, result.Seconds, result.PeakBytes, result.Caps }, Is.All.Null);
        });
    }

    [Test]
    public void ATicketNotInTheFormOfOneIsNotEchoedTest()
    {
        var result = ProofReplayCopy.Fault(ProofResultWords.KERNEL, "anything a stranger wrote", new ProofPackageException(ProofResultWords.TICKET_INVALID, "no ticket"));

        Assert.That(result.Ticket, Is.Empty);
    }

    [Test]
    public void AnInputRefusedBeforeAnyProgramHasThePrecheckAndNoRunTest()
    {
        var package = ProofReplayPackages.Sample();
        var precheck = new ProofExportCheckData { Verdict = ProofExportCodes.TERM_TOO_DEEP, Line = 12, Reason = "a term deeper than 16384" };

        var result = ProofReplayCopy.Refused(package, precheck, "");

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED)));
            Assert.That(result.Precheck, Is.SameAs(precheck));
            Assert.That(result.ExportSha256, Is.Null, "the export was not read to its end");
            Assert.That(new object?[] { result.Ending, result.Seconds, result.PeakBytes, result.Caps }, Is.All.Null);
            Assert.That(result.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(result.Ticket, Is.EqualTo(package.Ticket));
        });
    }

    [Test]
    public void AProgramThatEndedByItselfHasItsEndingTest()
    {
        var result = Ran(new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 1, Seconds = 12.34567, PeakMemory = 1_449_551_462 },
            ProofResultWords.COMPLETED, ProofResultWords.STATEMENT_MISMATCH, "error: Const does not match between challenge and target 'Nat.card'");

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending!.ExitCode, Is.EqualTo(1));
            Assert.That(result.Ending.Signal, Is.Null);
            Assert.That(result.Ending.Message, Is.EqualTo("error: Const does not match between challenge and target 'Nat.card'"));
            Assert.That(result.Seconds, Is.EqualTo(12.346));
            Assert.That(result.PeakBytes, Is.EqualTo(1_449_551_462));
            Assert.That(result.Caps, Is.Not.Null);
            Assert.That(result.Sandbox, Is.EqualTo(ProofResultWords.BWRAP));
            Assert.That(result.ChallengeExportSha256, Is.EqualTo(new string('e', 64)));
        });
    }

    [Test]
    public void AProgramThatDiedByASignalHasTheSignalAndNoExitTest()
    {
        var result = Ran(new ProofProcessResult { Ending = ProofProcessEnding.Signaled, ExitCode = null, Signal = 6, Seconds = 3 },
            ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "thread 'thread_0' has overflowed its stack");

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending!.Signal, Is.EqualTo(6));
            Assert.That(result.Ending.ExitCode, Is.Null);
            Assert.That(result.PeakBytes, Is.Null, "no peak was measured");
        });
    }

    [TestCase(nameof(ProofProcessEnding.TimedOut), ProofResultWords.TIMEOUT)]
    [TestCase(nameof(ProofProcessEnding.MemoryCapped), ProofResultWords.MEMORY_CAP)]
    [TestCase(nameof(ProofProcessEnding.Cancelled), ProofResultWords.CANCELLED)]
    public void ACapOfOursIsNoEndingOfTheProgramsTest(string ending, string execution)
    {
        var result = Ran(new ProofProcessResult { Ending = Enum.Parse<ProofProcessEnding>(ending), ExitCode = 137, Seconds = 725, PeakMemory = 2L << 30 }, execution, ProofResultWords.UNDETERMINED, "");

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.Null);
            Assert.That(result.Seconds, Is.EqualTo(725));
            Assert.That(result.PeakBytes, Is.EqualTo(2L << 30));
            Assert.That(result.Caps, Is.Not.Null);
        });
    }

    [Test]
    public void AProgramThatDidNotStartHasNoRunTest()
    {
        var result = Ran(new ProofProcessResult { Ending = ProofProcessEnding.NotStarted, StartError = "bubblewrap did not start the program" },
            ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, "bubblewrap did not start the program");

        Assert.Multiple(() =>
        {
            Assert.That(new object?[] { result.Ending, result.Seconds, result.PeakBytes, result.Caps }, Is.All.Null);
            Assert.That(result.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.UNSUPPORTED));
        });
    }

    [Test]
    public void TheMessageIsNormalisedAndCutTest()
    {
        var message = $"error: Lean default exited with 1 in {FOLDER}/solution.ndjson " + new string('x', 2000);

        var result = Ran(new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 1, Seconds = 1 }, ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, message);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending!.Message, Has.Length.EqualTo(ProofCheckMessages.CAP));
            Assert.That(result.Ending.Message, Does.Not.Contain(FOLDER));
            Assert.That(result.Ending.Message, Does.StartWith("error: Lean default exited with 1 in " + ProofCheckRoots.ITEM));
        });
    }

    #endregion

    #region Tools

    private static ProofVerificationResultData Ran(ProofProcessResult process, string execution, string outcome, string message)
    {
        var package = ProofReplayPackages.Sample();
        var precheck = new ProofExportCheckData { Verdict = ProofExportCodes.ACCEPTED, Sha256 = package.ExportSha256, Bytes = package.ExportBytes };
        var run = new ProofReplayRun { Process = process, Execution = execution, Outcome = outcome, Message = message, Sandbox = ProofResultWords.BWRAP };
        return ProofReplayCopy.Ran(package, precheck, new string('e', 64), run, ProofCheckRoots.Of(FOLDER, [], "/opt/toolchain", [FOLDER]));
    }

    #endregion
}
