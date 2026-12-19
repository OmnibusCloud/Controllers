using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// The tables of the full stage's endings on the real endings of the build server's drills
/// (<c>Replay/Fixtures</c>): every fixture of every platform is read as its drill says, by the table of
/// its program, on every platform these tests run on; a drill whose fixture is missing fails. And the
/// form a fixture holds an ending in: what differs from one run to the next on one machine is taken out
/// (the number the system gave a thread, a checking thread's own number, a panic that several threads
/// repeated in any order), and nothing else.
/// </summary>
[TestFixture]
public sealed class ProofReplayFixtureTests
{
    #region Constants

    private const string NOTE = "stderr note: run with `RUST_BACKTRACE=1` environment variable to display a backtrace\n";
    private const string JOIN = "stderr thread 'main' (12311) panicked at src/tc.rs:173:26:\nstderr A thread in `check_all_declars` panicked while being joined: Any { .. }\n";

    #endregion

    #region Fixture Tests

    [TestCaseSource(typeof(ProofReplayFixture), nameof(ProofReplayFixture.DRILLS))]
    public void EveryRealEndingIsReadAsItsDrillSaysTest((string Name, string Execution, string Outcome) drill)
    {
        var fixtures = ProofReplayFixture.All(drill.Name);
        Assert.That(fixtures, Is.Not.Empty, $"the drill {drill.Name} has a fixture");

        Assert.Multiple(() =>
        {
            foreach (var path in fixtures)
            {
                var fixture = ProofReplayFixture.Read(path);
                var (execution, outcome, message) = drill.Name.StartsWith("compare", StringComparison.Ordinal)
                    ? ProofConfirmEndings.Classify(fixture.Process(), fixture.Output)
                    : ProofKernelEndings.Classify(fixture.Process(), fixture.Output);
                Assert.That((execution, outcome), Is.EqualTo((drill.Execution, drill.Outcome)), Path.GetFileName(path) + ": " + message);
            }
        });
    }

    [Test]
    public void EveryPlatformHasAFixtureOfEveryDrillTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var (name, _, _) in ProofReplayFixture.DRILLS)
            {
                foreach (var platform in new[] { "linux-x64", "win-x64", "osx-arm64" })
                    Assert.That(File.Exists(ProofReplayFixture.Path(name, platform)), Is.True, $"{name} on {platform}");
            }
        });
    }

    #endregion

    #region Canonical Tests

    [Test]
    public void TheNumbersOfThreadsAreTakenOutTest()
    {
        var written = "exit 101\nstderr thread 'thread_2' (12316) panicked at src/tc.rs:955:71:\nstderr assertion failed: self.def_eq(u, v)\n" + NOTE + JOIN;

        var canonical = ProofReplayFixture.Canonical(written);

        Assert.That(canonical, Is.EqualTo("exit 101\nstderr thread 'thread_N' panicked at src/tc.rs:955:71:\nstderr assertion failed: self.def_eq(u, v)\n" + NOTE
                                          + "stderr thread 'main' panicked at src/tc.rs:173:26:\nstderr A thread in `check_all_declars` panicked while being joined: Any { .. }\n"));
    }

    [Test]
    public void APanicRepeatedByOtherThreadsIsWrittenOnceInAnyOrderTest()
    {
        static string Panic(int thread, int number) =>
            $"stderr thread 'thread_{thread}' ({number}) panicked at src/tc.rs:230:13:\nstderr declaration not found in infer_const, Classical.choice\n";

        var once = ProofReplayFixture.Canonical("exit 101\n" + Panic(3, 12324) + NOTE + JOIN);
        var thrice = ProofReplayFixture.Canonical("exit 101\n" + Panic(0, 12321) + NOTE + Panic(2, 12323) + JOIN + Panic(1, 12322));

        Assert.That(thrice, Is.EqualTo(once));
    }

    [Test]
    public void PanicsOfOtherWordsAreAllKeptTest()
    {
        var written = "exit 101\nstderr thread 'thread_0' (1) panicked at src/tc.rs:230:13:\nstderr declaration not found in infer_const, propext\n" + NOTE
                      + "stderr thread 'thread_1' (2) panicked at src/tc.rs:230:13:\nstderr declaration not found in infer_const, Quot.sound\n" + JOIN;

        var canonical = ProofReplayFixture.Canonical(written);

        Assert.Multiple(() =>
        {
            Assert.That(canonical, Does.Contain("propext"));
            Assert.That(canonical, Does.Contain("Quot.sound"));
            Assert.That(canonical.Split('\n'), Has.Exactly(3).Matches<string>(line => line.Contains(" panicked at ", StringComparison.Ordinal)));
        });
    }

    [Test]
    public void AnEndingWithoutThreadsIsLeftAsWrittenTest()
    {
        const string written = "exit 1\nstdout Running Lean default kernel on solution\nstdout Lean default kernel rejected the solution\n"
                               + "stderr WARNING: Sandbox disabled, this run is not trustworthy.\nstderr error: Lean default exited with 1\n";

        Assert.That(ProofReplayFixture.Canonical(written), Is.EqualTo(written));
    }

    #endregion
}
