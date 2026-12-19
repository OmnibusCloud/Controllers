using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// What the iterations of Parallel.ForEach share and what they do not: a variable declared in the
/// block is each iteration's own, one declared around it is everybody's; <c>Continue</c> ends its own
/// iteration, <c>Break</c> lets no new one begin, and neither touches the loop around.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialParallelForEachScopeTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Variables Tests

    [Test]
    public void AVariableOfTheBlockBelongsToItsIterationTest()
    {
        var run = JobRun.OfBody("""
            IntCollection:xs = Int.Range(0, 2000);
            Parallel.ForEach(x in xs)
            {
                Int:y = x;
                If(x != y) { Trace("another iteration's"); }
            }
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(run.Messages, Is.Empty);
    }

    [Test]
    public void AVariableOfANestedBlockBelongsToItsIterationTest()
    {
        var run = JobRun.OfBody("""
            Parallel.ForEach(x in [1, 2, 3, 4])
            {
                If(x > 0)
                {
                    Int:y = x;
                    Pause(50);
                    If(x != y) { Trace("another iteration's"); }
                }
            }
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(run.Messages, Is.Empty);
    }

    [Test]
    public void EveryIterationFindsAVariableOfTheBlockAsItIsDeclaredTest()
    {
        var run = JobRun.OfBody("""
            Parallel.ForEach(x in [1, 2, 3, 4, 5, 6, 7, 8])
            {
                Int:seen;
                Trace(seen);
                seen = x;
            }
            """).Start().Finish();

        Assert.That(run.Messages, Has.Count.EqualTo(8).And.All.EqualTo("0"));
    }

    [Test]
    public void AVariableAroundTheBlockIsSharedAsBeforeTest()
    {
        var run = JobRun.OfBody("""
            Int:last = 0;
            Parallel.ForEach(x in [7, 7, 7]) { last = x; }
            Trace(last);
            """).Start().Finish();

        Assert.That(run.Messages, Is.EqualTo(new[] { "7" }));
    }

    #endregion

    #region Break Tests

    [Test]
    public void ContinueEndsItsOwnIterationTest()
    {
        var run = JobRun.OfBody("""
            Parallel.ForEach(x in [1, 2, 3, 4])
            {
                If(x == 2) { Continue; }
                Trace(x);
            }
            Trace("after");
            """).Start().Finish();

        Assert.That(run.Messages.SkipLast(1), Is.EquivalentTo(new[] { "1", "3", "4" }));
        Assert.That(run.Messages.Last(), Is.EqualTo("after"));
    }

    [Test]
    public void BreakLetsNoNewIterationBeginTest()
    {
        var run = JobRun.OfBody("""
            IntCollection:xs = Int.Range(0, 100000);
            Parallel.ForEach(x in xs) { Break; Trace("after the break"); }
            Trace("after");
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(run.Messages, Is.EqualTo(new[] { "after" }));
    }

    [Test]
    public void AnIterationThatRunsWhenAnotherBreaksGoesToItsEndTest()
    {
        Assume.That(Environment.ProcessorCount, Is.GreaterThanOrEqualTo(2), "two items run at once on two processors");

        var run = JobRun.OfBody("""
            Parallel.ForEach(x in [1, 2])
            {
                If(x == 2) { Pause(200); Break; }
                Pause(1000);
                Trace("one went to its end");
            }
            """).Start().Finish();

        Assert.That(run.Messages, Is.EqualTo(new[] { "one went to its end" }));
    }

    [TestCase("Break")]
    [TestCase("Continue")]
    public void TheLoopAroundGoesOnTest(string activity)
    {
        var run = JobRun.OfBody($$"""
            Loop(3)
            {
                Parallel.ForEach(x in [1, 2]) { {{activity}}; }
                Trace("the loop goes on");
            }
            """).Start().Finish();

        Assert.That(run.Messages, Has.Count.EqualTo(3).And.All.EqualTo("the loop goes on"));
    }

    #endregion
}
