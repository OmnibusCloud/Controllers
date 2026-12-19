using System.Globalization;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Variables.Tests.Activities;

/// <summary>
/// A parameter that was given and cannot be read is an error, also where the parameter may be left
/// out: it used to count as left out, and the script went on with another value.
/// </summary>
[TestFixture]
public sealed class WitActivityGivenParametersTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Given Tests

    [TestCase("Color:c = Color(1, 2, 3, 300);", "Alpha")]
    [TestCase("Color:c = Color(1, 2, 3, missing);", "Alpha")]
    [TestCase("DateTime:d = DateTime(2026, 1, 2, missing, 30, 0);", "Hour")]
    [TestCase("DateTime:d = DateTime(2026, 1, 2, 10, -1, 0);", "Minute")]
    [TestCase("DateTime:d = DateTime(2026, 1, 2, 10, 30, missing);", "Second")]
    [TestCase("Double:h = 10; DateTime:d = DateTime(2026, 1, 2, h, 30, 0);", "Hour")]
    [TestCase("DateTimeOffset:d = DateTimeOffset(2026, 1, 2, 10, 30, missing);", "Second")]
    [TestCase("DateTimeOffset:d = DateTimeOffset(2026, 1, 2, 10, 30, 0, missing);", "Offset")]
    [TestCase("TimeSpan:t = TimeSpan(missing, 1, 2, 3);", "Days")]
    [TestCase("TimeSpan:t = TimeSpan(-1, 1, 2, 3);", "Days")]
    [TestCase("TimeSpan:t = TimeSpan(1, 1, 2, 3, missing);", "Milliseconds")]
    public void AParameterThatCannotBeReadIsNamedTest(string script, string parameter)
    {
        var run = JobRun.OfBody(script).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain($"parameter {parameter} "));
    }

    #endregion

    #region As Before Tests

    [TestCase("Color:v = Color(1, 2, 3);", "#FF010203")]
    [TestCase("Color:v = Color(1, 2, 3, 4);", "#04010203")]
    [TestCase("DateTime:v = DateTime(2026, 1, 2);", "01/02/2026 00:00:00")]
    [TestCase("DateTime:v = DateTime(2026, 1, 2, 3, 4, 5);", "01/02/2026 03:04:05")]
    [TestCase("DateTimeOffset:v = DateTimeOffset(2026, 1, 2);", "01/02/2026 00:00:00 +00:00")]
    [TestCase("DateTimeOffset:v = DateTimeOffset(2026, 1, 2, 3, 4, 5);", "01/02/2026 03:04:05 +00:00")]
    [TestCase("TimeSpan:o = TimeSpan(2, 0, 0); DateTimeOffset:v = DateTimeOffset(2026, 1, 2, 3, 4, 5, o);", "01/02/2026 03:04:05 +02:00")]
    [TestCase("TimeSpan:v = TimeSpan(1, 2, 3);", "01:02:03")]
    [TestCase("TimeSpan:v = TimeSpan(4, 1, 2, 3);", "4.01:02:03")]
    [TestCase("TimeSpan:v = TimeSpan(4, 1, 2, 3, 5);", "4.01:02:03.0050000")]
    public void WhatIsLeftOutHasItsDefaultTest(string script, string expected)
    {
        var run = JobRun.OfBody(script).Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(Convert.ToString(run["v"], CultureInfo.InvariantCulture), Is.EqualTo(expected));
    }

    #endregion
}
