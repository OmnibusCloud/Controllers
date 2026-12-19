using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// A Timer ends when its last iteration has ended, with that iteration's failure if it failed; it
/// refuses an interval or a limit that would keep it running for ever, sees a cancel at once, and
/// <c>Break</c> stops it.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialTimerEndTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Iterations Tests

    [Test]
    public void TheTimerWaitsForItsIterationsTest()
    {
        var run = JobRun.OfBody("""
            Timer(50, 100)
            {
                Pause(500);
                Trace("iteration");
            }
            Trace("after");
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(run.Messages, Is.EqualTo(new[] { "iteration", "iteration", "after" }));
    }

    [Test]
    public void AnIterationThatFailsLateFailsTheJobTest()
    {
        var run = JobRun.OfBody("""
            Timer(50, 100)
            {
                Pause(500);
                Trace("failing", true);
            }
            Trace("after");
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Messages, Does.Not.Contain("after"));
    }

    #endregion

    #region End Tests

    [TestCase("Timer(0, 100)")]
    [TestCase("Timer(-1, 100)")]
    [TestCase("Timer(-1)")]
    public void AnIntervalThatNeverPassesIsRefusedTest(string timer)
    {
        var run = JobRun.OfBody($"{timer} {{ Trace(\"tick\"); }}").Start();

        Assert.That(Ends(run), Is.True, "the timer runs for ever");
        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("at least 1 ms"));
    }

    [TestCase("Long:limit = 100;")]
    [TestCase("")]
    public void ALimitThatCannotBeReadIsRefusedTest(string declaration)
    {
        var run = JobRun.OfBody($"{declaration} Timer(20, limit) {{ Trace(\"tick\"); }}").Start();

        Assert.That(Ends(run), Is.True, "the timer runs without a limit");
        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("Timeout"));
    }

    [TestCase("Timer(20)")]
    [TestCase("Timer(20, 60000)")]
    public void BreakStopsTheTimerTest(string timer)
    {
        var run = JobRun.OfBody($$"""
            Loop(2)
            {
                {{timer}} { Trace("tick"); Break; Trace("after the break"); }
                Trace("the loop goes on");
            }
            """).Start();

        Assert.That(Ends(run), Is.True, "the timer runs on");
        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(run.Messages, Does.Contain("tick").And.Not.Contain("after the break"));
        Assert.That(run.Messages.Count(message => message == "the loop goes on"), Is.EqualTo(2));
    }

    [Test]
    public void ACancelDoesNotWaitForTheIntervalTest()
    {
        var run = JobRun.OfBody("Timer(30000) { Trace(\"tick\"); }").On("tick", JobRun.CancelSoon).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
        Assert.That(run.Status.Duration, Is.LessThan(JobWaits.LONG_PAUSE / 2), "the cancel was seen only when the interval was over");
    }

    #endregion

    #region Tools

    private static bool Ends(JobRun run)
    {
        bool ended = run.FinishesIn(TimeSpan.FromSeconds(5));
        if (!ended)
            run.Cancel();

        return ended;
    }

    #endregion
}
