using System.Diagnostics;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofProcessPrograms;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The runner on the platform the tests run on, with the platform's own programs: what a program
/// says is read line by line on both streams without stalling it, within bounds; only the given
/// environment reaches it; the caps and a cancel end the whole process tree, and so does the end
/// of the program, so that nothing it started runs on or holds a pipe open; under a silence cap the
/// wall-clock cap counts from the program's first output; the peak memory and the program's own
/// ending are kept.
/// </summary>
[TestFixture]
public sealed class ProofProcessRunnerTests
{
    #region Constants

    private static readonly TimeSpan CAP = TimeSpan.FromSeconds(60);

    /// <summary>Longer than any test's wait for a tree that was ended, far shorter than what the tree would run on its own.</summary>
    private static readonly TimeSpan QUICK = TimeSpan.FromSeconds(20);

    #endregion

    #region Fields

    private string m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), "proof-runner-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_folder);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(m_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region Output Tests

    [Test]
    public void TheLinesOfStandardOutputAreHandedOnTest()
    {
        var (result, sink) = Run(Shell("echo one&echo two&echo three", "echo one; echo two; echo three", CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.ExitCode, Is.Zero);
            Assert.That(sink.Lines, Is.EqualTo(new[] { "one", "two", "three" }));
            Assert.That(result.Seconds, Is.GreaterThan(0));
        });
    }

    [Test]
    public void TheExitCodeIsKeptTest()
    {
        var (result, _) = Run(Shell("exit /b 3", "exit 3", CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.ExitCode, Is.EqualTo(3));
            Assert.That(result.Signal, Is.Null);
        });
    }

    [Test]
    public void BothStreamsAreReadWithoutStallingTest()
    {
        var (result, sink) = Run(Shell("for /l %i in (1,1,5000) do @(echo out %i& echo err %i 1>&2)",
            "i=1; while [ $i -le 5000 ]; do echo \"out $i\"; echo \"err $i\" >&2; i=$((i+1)); done", CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(sink.Lines, Has.Count.EqualTo(5000));
            Assert.That(sink.Lines[^1], Is.EqualTo("out 5000"));
            Assert.That(result.ErrorTail.TrimEnd(), Does.EndWith("err 5000"));
            Assert.That(result.ErrorTail, Has.Length.LessThanOrEqualTo(ProofProcessRequest.DEFAULT_ERROR_TAIL));
        });
    }

    [Test]
    public void ALineLongerThanTheLineCapIsCountedAndTheRestReadTest()
    {
        var request = Shell("echo 0123456789abcdef&echo end", "echo 0123456789abcdef; echo end", CAP);
        var (result, sink) = Run(With(request, lineCap: 10));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(sink.Overlongs, Has.Count.EqualTo(1));
            Assert.That(sink.Overlongs[0], Is.GreaterThanOrEqualTo(16));
            Assert.That(sink.Lines, Is.EqualTo(new[] { "end" }));
        });
    }

    [Test]
    public void OutputPastTheCapIsDrainedAndNotHeldTest()
    {
        var request = Shell("for /l %i in (10,1,59) do @echo line %i", "i=10; while [ $i -le 59 ]; do echo \"line $i\"; i=$((i+1)); done", CAP);
        var (result, sink) = Run(With(request, outputCap: 100));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.OutputBytes, Is.EqualTo(100));
            Assert.That(result.OutputDropped, Is.GreaterThan(200));
            Assert.That(sink.Lines.Take(3), Is.EqualTo(new[] { "line 10", "line 11", "line 12" }));
        });
    }

    #endregion

    #region Environment Tests

    [Test]
    public void OnlyTheGivenEnvironmentReachesTheProgramTest()
    {
        Environment.SetEnvironmentVariable("PROOF_TEST_LEAKED", "leaked");
        try
        {
            var request = Shell("set", "env", CAP);
            var variables = new Dictionary<string, string>(request.Environment) { ["PROOF_TEST_GIVEN"] = "given" };
            var (result, sink) = Run(new ProofProcessRequest
            {
                Program = request.Program,
                Arguments = request.Arguments,
                Folder = m_folder,
                Environment = variables,
                WallCap = CAP
            });

            Assert.Multiple(() =>
            {
                Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
                Assert.That(sink.Lines, Has.Some.EqualTo("PROOF_TEST_GIVEN=given"));
                Assert.That(sink.Lines, Has.None.StartsWith("PROOF_TEST_LEAKED"));
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("PROOF_TEST_LEAKED", null);
        }
    }

    [Test]
    public void TheProgramRunsInItsFolderTest()
    {
        var (result, _) = Run(Shell("echo x> marker.txt", "echo x > marker.txt", CAP, m_folder));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(File.Exists(Path.Combine(m_folder, "marker.txt")), Is.True);
        });
    }

    #endregion

    #region Cap Tests

    [Test]
    public void TheWallCapEndsTheWholeTreeTest()
    {
        // The program and a child it left in the background both hold the pipes: the run ends
        // soon after the cap only when the child is ended too.
        var watch = Stopwatch.StartNew();
        var (result, _) = Run(Shell("start /b ping -n 120 127.0.0.1 >nul & ping -n 120 127.0.0.1 >nul",
            "sleep 120 & sleep 120", TimeSpan.FromSeconds(2)));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.TimedOut));
            Assert.That(watch.Elapsed, Is.LessThan(QUICK));
        });
    }

    [Test]
    public void AProgramThatSaysNothingIsEndedByTheSilenceCapTest()
    {
        var watch = Stopwatch.StartNew();
        var watcher = new ProofProcessWatcherLog();
        var (result, _) = Run(With(Shell("ping -n 120 127.0.0.1 >nul", "sleep 120", CAP), silenceCap: TimeSpan.FromSeconds(2), watcher: watcher));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Silent));
            Assert.That(result.SpokeAfter, Is.Null);
            Assert.That(watcher.Spoken, Is.Zero);
            Assert.That(watch.Elapsed, Is.LessThan(QUICK));
        });
    }

    [Test]
    public void TheWallCapCountsFromTheFirstOutputTest()
    {
        // It says its word after four seconds, past the wall cap of three, and runs on for far longer than that cap.
        var watcher = new ProofProcessWatcherLog();
        var (result, sink) = Run(With(Shell("ping -n 5 127.0.0.1 >nul& echo here& ping -n 120 127.0.0.1 >nul", "sleep 4; echo here; sleep 120", TimeSpan.FromSeconds(3)),
            silenceCap: CAP, watcher: watcher));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.TimedOut));
            Assert.That(sink.Lines, Is.EqualTo(new[] { "here" }));
            Assert.That(result.SpokeAfter, Is.GreaterThan(3));
            Assert.That(result.Seconds - result.SpokeAfter!.Value, Is.InRange(2.9, QUICK.TotalSeconds));
            Assert.That(watcher.Spoken, Is.EqualTo(1));
            Assert.That(watcher.Samples, Is.GreaterThan(0));
        });
    }

    [Test]
    public void AProgramThatEndsBeforeItsCapsEndsByItselfTest()
    {
        var (result, sink) = Run(With(Shell("ping -n 4 127.0.0.1 >nul& echo here", "sleep 3; echo here", TimeSpan.FromSeconds(1)), silenceCap: CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited), "the wall cap had not begun to count");
            Assert.That(sink.Lines, Is.EqualTo(new[] { "here" }));
        });
    }

    [Test]
    public void WhatTheProgramLeftRunningIsEndedWithItTest()
    {
        var watch = Stopwatch.StartNew();
        var (result, sink) = Run(Shell("start /b ping -n 120 127.0.0.1 >nul & echo started", "sleep 120 & echo started", CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.ExitCode, Is.Zero);
            Assert.That(sink.Lines, Is.EqualTo(new[] { "started" }));
            Assert.That(watch.Elapsed, Is.LessThan(QUICK));
        });
    }

    [Test]
    public void ACancelEndsTheTreeTest()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        var watch = Stopwatch.StartNew();
        var (result, _) = Run(Shell("ping -n 120 127.0.0.1 >nul", "sleep 120", CAP), cancel.Token);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Cancelled));
            Assert.That(watch.Elapsed, Is.LessThan(QUICK));
        });
    }

    [Test]
    public void TheMemoryCapEndsTheTreeTest()
    {
        // The program would hold its memory far past the wall cap: only the memory cap ends it
        // before that.
        var (result, _) = Run(With(Hold(1024, 600, CAP), memoryCap: 256L << 20));

        Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.MemoryCapped));
    }

    [Test]
    public void AProgramWithinItsMemoryCapEndsByItselfTest()
    {
        var (result, _) = Run(With(Hold(100, 1, CAP), memoryCap: 256L << 20));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.ExitCode, Is.Zero);
        });
    }

    [Test]
    public void ThePeakMemoryOfTheTreeIsKeptTest()
    {
        var (result, _) = Run(Hold(200, 1, CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.PeakMemory, Is.GreaterThan(150L << 20));
        });
    }

    #endregion

    #region Ending Tests

    [Test]
    public void AProgramThatCannotStartIsNotStartedTest()
    {
        var (result, _) = Run(new ProofProcessRequest
        {
            Program = Path.Combine(m_folder, OperatingSystem.IsWindows() ? "missing.exe" : "missing"),
            Folder = m_folder,
            WallCap = CAP
        });

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.NotStarted));
            Assert.That(result.StartError, Is.Not.Empty);
        });
    }

    [Test]
    public void ADeathByASignalIsReportedTest()
    {
        if (OperatingSystem.IsWindows())
            Assert.Ignore("Windows has no signals: a crash there is an exception code, which the classifier holds.");

        var (result, _) = Run(Shell("", "kill -SEGV $$", CAP));

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Signaled));
            Assert.That(result.Signal, Is.EqualTo(11));
            Assert.That(result.ExitCode, Is.Null);
        });
    }

    #endregion

    #region Tools

    private (ProofProcessResult Result, ProofProcessLinesSink Sink) Run(ProofProcessRequest request, CancellationToken token = default)
    {
        var sink = new ProofProcessLinesSink();
        var result = ProofProcessRunner.Run(request, sink, token);
        TestContext.Out.WriteLine($"{result.Ending}, exit {result.ExitCode}, signal {result.Signal}, {result.Seconds:F2} s, peak {result.PeakMemory >> 20} MiB, {result.OutputBytes} bytes read, {result.OutputDropped} dropped {result.StartError}");
        return (result, sink);
    }

    private static ProofProcessRequest With(ProofProcessRequest request, int? lineCap = null, long? outputCap = null, long? memoryCap = null, TimeSpan? silenceCap = null,
        IProofProcessWatcher? watcher = null)
    {
        return new ProofProcessRequest
        {
            Program = request.Program,
            Arguments = request.Arguments,
            Folder = request.Folder,
            Environment = request.Environment,
            WallCap = request.WallCap,
            LineCap = lineCap ?? request.LineCap,
            OutputCap = outputCap ?? request.OutputCap,
            MemoryCap = memoryCap ?? request.MemoryCap,
            SilenceCap = silenceCap,
            Watcher = watcher
        };
    }

    #endregion
}
