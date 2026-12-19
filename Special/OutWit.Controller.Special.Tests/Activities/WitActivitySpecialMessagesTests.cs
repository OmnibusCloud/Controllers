using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// What an activity says when a parameter of a list cannot be read: the parameter and its place.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialMessagesTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Tests

    [TestCase("Return(1, missing);", "Values[1]")]
    [TestCase("TupleCollection:t = Zip([1], missing);", "Values[1]")]
    public void AParameterOfAListIsNamedByItsPlaceTest(string script, string parameter)
    {
        var run = JobRun.OfBody(script).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain($"Failed to get parameter {parameter}"));
    }

    #endregion
}
