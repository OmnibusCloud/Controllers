using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// How often a Loop runs: not at all for a count of 0, which is what a resumed run with nothing left
/// asks for; a count below that is a mistake.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialLoopLimitsTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Tests

    [TestCase("Loop(0)")]
    [TestCase("Int:n = 0; Loop(n)")]
    public void ACountOfZeroRunsNothingTest(string loop)
    {
        var run = JobRun.OfBody($"{loop} {{ Trace(\"pass\"); }}\nTrace(\"after\");").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run.Messages, Is.EqualTo(new[] { "after" }));
    }

    [TestCase("Loop(-1)", "-1")]
    [TestCase("Loop(missing)", "IterationsCount")]
    public void ANegativeOrMissingCountFailsTest(string loop, string reason)
    {
        var run = JobRun.OfBody($"{loop} {{ Trace(\"pass\"); }}").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain(reason));
        Assert.That(run.Messages, Is.Empty);
    }

    #endregion
}
