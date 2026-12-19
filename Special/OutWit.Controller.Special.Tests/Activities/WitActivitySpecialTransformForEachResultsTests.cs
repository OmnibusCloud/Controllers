using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// Transform.ForEach works every time it is reached, and what it returns is in its collection or the
/// job fails: a typed collection takes a list whole or not at all, and the script must not go on with
/// the values the collection had before.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialTransformForEachResultsTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Repeat Tests

    [Test]
    public void ItWorksInEveryPassOfALoopTest()
    {
        var run = JobRun.OfBody("""
            IntCollection:out;
            Loop(3)
            {
                out = Transform.ForEach(x in [1, 2, 3]) => Int(x);
                Trace(out);
            }
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run.Messages, Is.EqualTo(new[] { "1, 2, 3", "1, 2, 3", "1, 2, 3" }));
    }

    [Test]
    public void ACompiledJobRunsASecondTimeTest()
    {
        IWitJob job = WitEngineSdk.Instance.Compile("Job:TestJob() { IntCollection:out = Transform.ForEach(x in [1, 2]) => Int(x); }");

        Assert.That(JobRun.Of(job).Start().Finish().Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(JobRun.Of(job).Start().Finish().Result, Is.EqualTo(WitProcessingResult.Completed));
    }

    #endregion

    #region Results Tests

    [Test]
    public void AValueOfAnotherTypeFailsTheJobTest()
    {
        var run = JobRun.OfBody("""
            IntCollection:out = [7, 8];
            out = Transform.ForEach(x in [1.5, 2.5]) => Double(x);
            Trace("went on");
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("'out'").And.Contain("value 1 is of type Double, the collection holds Int32"));
        Assert.That(run.Messages, Is.Empty);
    }

    [Test]
    public void ANullFailsTheJobAndSaysWhichTest()
    {
        var run = JobRun.OfBody("""
            ObjectCollection:items = [1, null, 3];
            IntCollection:out = Transform.ForEach(x in items) => Object(x);
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("value 2 is null"));
    }

    [Test]
    public void ACollectionOfObjectsTakesEverythingAsBeforeTest()
    {
        var run = JobRun.OfBody("ObjectCollection:out = Transform.ForEach(x in [1, null, \"a\"]) => Object(x);").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run["out"], Is.EqualTo(new object?[] { 1, null, "a" }));
    }

    [Test]
    public void NoItemsLeaveAnEmptyCollectionAsBeforeTest()
    {
        var run = JobRun.OfBody("""
            IntCollection:none;
            IntCollection:out = [7, 8];
            out = Transform.ForEach(x in none) => Int(x);
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run["out"], Is.Empty);
    }

    [TestCase("nowhere = ")]
    [TestCase("Object:one; one = ")]
    [TestCase("")]
    public void WithNoCollectionToReturnIntoNothingIsStoredAsBeforeTest(string assignment)
    {
        var run = JobRun.OfBody($"{assignment}Transform.ForEach(x in [1, 2]) => Int(x);\nTrace(\"went on\");").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run.Messages, Is.EqualTo(new[] { "went on" }));
    }

    [Test]
    public void ATransformerThatFailsIsTheReasonOfTheFailureTest()
    {
        var run = JobRun.OfBody("""
            ObjectCollection:items = [1, "not a number"];
            IntCollection:out = Transform.ForEach(x in items) => Int(x);
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("\"Int\"").And.Not.Contain("the collection holds"));
    }

    #endregion
}
