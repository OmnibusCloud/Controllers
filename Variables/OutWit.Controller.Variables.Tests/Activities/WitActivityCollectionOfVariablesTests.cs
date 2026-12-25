using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Variables.Tests.Activities;

/// <summary>
/// A list of variables makes a collection of every type, as it always did of numbers: alone, beside
/// constants and more than once.
/// </summary>
[TestFixture]
public sealed class WitActivityCollectionOfVariablesTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Tests

    [TestCase("Guid", "NewGuid()", "\"00112233-4455-6677-8899-aabbccddeeff\"")]
    [TestCase("Color", "Color(1, 2, 3)", "\"#FF0000\"")]
    [TestCase("DateTime", "DateTime(2026, 1, 2)", "\"2026-01-03\"")]
    [TestCase("DateTimeOffset", "DateTimeOffset(2026, 1, 2)", "\"2026-01-03T00:00:00Z\"")]
    [TestCase("TimeSpan", "TimeSpan(1, 2, 3)", "\"04:05:06\"")]
    [TestCase("Int", "4", "5")]
    [TestCase("String", "\"a\"", "\"b\"")]
    public void ACollectionTakesVariablesOfItsTypeTest(string type, string value, string constant)
    {
        var run = JobRun.OfBody($"""
            {type}:item = {value};
            {type}Collection:all = [item, {constant}, item];
            """).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);

        var all = ((System.Collections.IEnumerable)run["all"]!).Cast<object?>().ToList();

        Assert.That(all, Has.Count.EqualTo(3));
        Assert.That(all[0], Is.EqualTo(run["item"]).And.EqualTo(all[2]));
        Assert.That(all[1], Is.Not.Null.And.Not.EqualTo(all[0]));
    }

    [TestCase("Guid")]
    [TestCase("Color")]
    [TestCase("DateTime")]
    [TestCase("DateTimeOffset")]
    [TestCase("TimeSpan")]
    public void AVariableOfAnotherTypeIsRefusedTest(string type)
    {
        var run = JobRun.OfBody($"Int:item = 1;\n{type}Collection:all = [item];").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
    }

    #endregion
}
