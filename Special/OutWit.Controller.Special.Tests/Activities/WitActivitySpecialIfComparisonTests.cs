using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Activities;

/// <summary>
/// If compares numbers by their value. A whole constant of a script is read as an integer and one with
/// a fraction as a double, whatever the variable beside it is, so a comparison by type made
/// <c>x == 10</c> false for a double of 10 and <c>x &gt; 5</c> an error.
/// </summary>
[TestFixture]
public sealed class WitActivitySpecialIfComparisonTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Numbers Tests

    [TestCase("Int:x = 10;", "x == 10", true)]
    [TestCase("Int:x = 10;", "x > 5", true)]
    [TestCase("Int:x = 10;", "x < 5.5", false)]
    [TestCase("Int:x = 10;", "x > 9.5", true)]
    [TestCase("Int:x = 10;", "x < 5000000000", true)]
    [TestCase("Double:x = 10;", "x == 10", true)]
    [TestCase("Double:x = 10;", "x == 10.0", true)]
    [TestCase("Double:x = 10;", "x != 10.0", false)]
    [TestCase("Double:x = 10;", "x > 5", true)]
    [TestCase("Double:x = 10;", "x > 5.0", true)]
    [TestCase("Double:x = 10;", "x <= 10", true)]
    [TestCase("Double:x = 0.1;", "x == 0.1", true)]
    [TestCase("Long:x = 10;", "x == 10", true)]
    [TestCase("Long:x = 10;", "x > 5", true)]
    [TestCase("Long:x = 9007199254740993;", "x == 9007199254740992", false)]
    [TestCase("Long:x = 9007199254740993;", "x == 9007199254740993", true)]
    [TestCase("ULong:x = 18446744073709551615;", "x > 0", true)]
    [TestCase("ULong:x = 18446744073709551615;", "x > -1", true)]
    [TestCase("Float:x = 0.1;", "x == 0.1", true)]
    [TestCase("Float:x = 1.5;", "x > 0.5", true)]
    [TestCase("Decimal:x = 0.1;", "x == 0.1", true)]
    [TestCase("Decimal:x = 1.5;", "x >= 1.5", true)]
    [TestCase("Byte:x = 3;", "x == 3", true)]
    [TestCase("Byte:x = 3;", "x < -3", false)]
    [TestCase("UInt:x = 3;", "x < 5", true)]
    [TestCase("Int:a = 5; Double:b = 5;", "a == b", true)]
    [TestCase("Int:a = 5; Long:b = 6;", "a < b", true)]
    [TestCase("Decimal:a = 1.5; Double:b = 1.25;", "a > b", true)]
    [TestCase("Float:a = 1.5; Double:b = 1.5;", "a == b", true)]
    [TestCase("Double:x = 10;", "10 == x", true)]
    [TestCase("Double:x = 10;", "5 < x", true)]
    [TestCase("", "1 == 1.0", true)]
    [TestCase("", "2 > 1.5", true)]
    public void NumbersAreComparedByValueTest(string declarations, string condition, bool taken)
    {
        Assert.That(Taken(declarations, condition), Is.EqualTo(taken), condition);
    }

    [TestCase("==", false)]
    [TestCase("!=", true)]
    [TestCase("<", false)]
    [TestCase("<=", false)]
    [TestCase(">", false)]
    [TestCase(">=", false)]
    public void NothingIsEqualToNotANumberOrBesideItTest(string condition, bool taken)
    {
        // An iterative solve whose residual became NaN has not converged.
        Assert.That(TakenWith(double.NaN, condition, 0.5), Is.EqualTo(taken));
        Assert.That(TakenWith(0.5, condition, double.NaN), Is.EqualTo(taken));
        Assert.That(TakenWith(double.NaN, condition, double.NaN), Is.EqualTo(taken));
    }

    #endregion

    #region As Before Tests

    [TestCase("String:a = \"x\"; String:b = \"x\";", "a == b", true)]
    [TestCase("String:a = \"x\";", "a == \"y\"", false)]
    [TestCase("String:a = \"x\";", "a != \"y\"", true)]
    [TestCase("String:a = \"a\";", "a < \"b\"", true)]
    [TestCase("String:a = \"1\";", "a == 1", false)]
    [TestCase("Bool:a = true;", "a == true", true)]
    [TestCase("Bool:a = true; Bool:b = false;", "a && b", false)]
    [TestCase("Bool:a = true; Bool:b = false;", "a || b", true)]
    [TestCase("String:a;", "a == null", true)]
    [TestCase("Int:a = 0;", "a == null", false)]
    public void WhatIsNotANumberIsComparedAsBeforeTest(string declarations, string condition, bool taken)
    {
        Assert.That(Taken(declarations, condition), Is.EqualTo(taken), condition);
    }

    [Test]
    public void ANumberHasNoPlaceBesideATextAsBeforeTest()
    {
        var run = JobRun.OfBody("If(\"a\" < 5) { Trace(\"taken\"); }").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
    }

    #endregion

    #region Tools

    private static bool Taken(string declarations, string condition)
    {
        return Taken(JobRun.OfBody($"{declarations}\nIf({condition}) {{ Trace(\"taken\"); }}").Start());
    }

    private static bool TakenWith(double left, string condition, double right)
    {
        return Taken(JobRun.Of($"Job:TestJob(Double:left, Double:right) {{ If(left {condition} right) {{ Trace(\"taken\"); }} }}").Start(left, right));
    }

    private static bool Taken(JobRun run)
    {
        run.Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);

        return run.Messages.Contains("taken");
    }

    #endregion
}
