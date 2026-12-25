using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// A loop keeps no record of the activities that completed in it: one status object for each of them
/// would be held until the job ends. What failed is kept, with its message.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialLoopStatusTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Tests

    [TestCase("Loop(500)")]
    [TestCase("ForEach(x in xs)")]
    [TestCase("Parallel.ForEach(x in xs)")]
    [TestCase("Transform.ForEach(x in xs) => Int(x)")]
    public void CompletedActivitiesOfALoopLeaveNoStatusTest(string loop)
    {
        string block = loop.Contains("=>") ? ";" : " { Int:y = 1; }";
        var run = JobRun.OfBody($"IntCollection:xs = Int.Range(0, 500);\n{loop}{block}").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run.Status.Children, Has.Count.EqualTo(2), "the job keeps the status of its own activities");
        Assert.That(run.Status.Children.Sum(child => child.Children.Count), Is.Zero);
    }

    [TestCase("Loop(3)")]
    [TestCase("ForEach(x in [1, 2, 3])")]
    [TestCase("Parallel.ForEach(x in [1, 2, 3])")]
    public void AFailureInALoopIsKeptTest(string loop)
    {
        var run = JobRun.OfBody($"{loop} {{ Trace(\"failing\", true); }}").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("\"Trace\""));
        Assert.That(run.Status.Children.Single().Children, Is.Not.Empty.And.All.Property(nameof(IWitProcessingStatus.Result)).EqualTo(WitProcessingResult.Failed));
    }

    #endregion
}
