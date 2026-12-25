using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// Break and Continue leave every block between them and their loop: what stands after them in an If,
/// an Invoke or a Delay does not run.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialBreakBlockTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Tests

    [TestCase("If(true)")]
    [TestCase("Invoke()")]
    [TestCase("Delay(1)")]
    public void NothingOfTheBlockRunsAfterBreakTest(string block)
    {
        var run = JobRun.OfBody($$"""
            Loop(3)
            {
                Trace("pass");
                {{block}}
                {
                    {{block}} { Break; Trace("inner"); }
                    Trace("outer");
                }
                Trace("loop");
            }
            Trace("after");
            """).Start().Finish();

        Assert.That(run.Messages, Is.EqualTo(new[] { "pass", "after" }));
    }

    [TestCase("If(true)")]
    [TestCase("Invoke()")]
    [TestCase("Delay(1)")]
    public void NothingOfTheBlockRunsAfterContinueTest(string block)
    {
        var run = JobRun.OfBody($$"""
            ForEach(x in [1, 2])
            {
                Trace("pass");
                {{block}}
                {
                    {{block}} { Continue; Trace("inner"); }
                    Trace("outer");
                }
                Trace("loop");
            }
            Trace("after");
            """).Start().Finish();

        Assert.That(run.Messages, Is.EqualTo(new[] { "pass", "pass", "after" }));
    }

    [Test]
    public void BreakOfAnInnerLoopLeavesTheBlockAroundThatLoopAloneTest()
    {
        var run = JobRun.OfBody("""
            If(true)
            {
                Loop(2) { Break; }
                Trace("the block goes on");
            }
            """).Start().Finish();

        Assert.That(run.Messages, Is.EqualTo(new[] { "the block goes on" }));
    }

    #endregion
}
