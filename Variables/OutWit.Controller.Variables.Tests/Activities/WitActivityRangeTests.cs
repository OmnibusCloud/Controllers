using System.Globalization;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Variables.Tests.Activities;

/// <summary>
/// The ranges of every numeric type: what they hold, where they end, and that each of them does end.
/// The values are counted first and computed from their place; adding the step up ran past the end of
/// a type's numbers and began again at their start, for ever.
/// </summary>
[TestFixture]
public sealed class WitActivityRangeTests
{
    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false, new TestLog());
    }

    #endregion

    #region Values Tests

    [TestCase("Int", "0, 5", "0 1 2 3 4")]
    [TestCase("Int", "0, 5, 2", "0 2 4")]
    [TestCase("Int", "0, 6, 2", "0 2 4")]
    [TestCase("Int", "-3, 3, 2", "-3 -1 1")]
    [TestCase("Int", "0, 5, 100", "0")]
    [TestCase("Long", "9223372036854775800, 9223372036854775807, 3", "9223372036854775800 9223372036854775803 9223372036854775806")]
    [TestCase("ULong", "18446744073709551610, 18446744073709551615, 2", "18446744073709551610 18446744073709551612 18446744073709551614")]
    [TestCase("Decimal", "0, 0.3, 0.1", "0 0.1 0.2")]
    [TestCase("Decimal", "1, 2", "1")]
    [TestCase("Float", "0, 0.5, 0.1", "0 0.1 0.2 0.3 0.4")]
    [TestCase("Double", "1.5, 4", "1.5 2.5 3.5")]
    public void ARangeHoldsItsStepsTest(string type, string arguments, string expected)
    {
        Assert.That(Text(Values(type, arguments)), Is.EqualTo(expected));
    }

    [TestCase("Double", "0, 1, 0.1", 10)]
    [TestCase("Double", "0, 2.1, 0.7", 3)]
    [TestCase("Double", "0, 0.3, 0.1", 3)]
    [TestCase("Double", "1000, 1000.3, 0.1", 3)]
    [TestCase("Double", "-1, 1, 0.1", 20)]
    [TestCase("Double", "0, 1, 0.3", 4)]
    [TestCase("Float", "0, 1, 0.1", 10)]
    [TestCase("Float", "0, 7, 0.7", 10)]
    [TestCase("Float", "0, 2.1, 0.7", 3)]
    public void TheEndOfAFloatingRangeIsNotInItTest(string type, string arguments, int count)
    {
        Assert.That(Values(type, arguments), Has.Count.EqualTo(count));
    }

    [Test]
    public void AFloatingRangeDoesNotGatherRoundingTest()
    {
        var values = Values("Double", "0, 100000, 0.1").Cast<double>().ToList();

        Assert.That(values, Has.Count.EqualTo(1_000_000));
        Assert.That(values[999_999], Is.EqualTo(99999.9).Within(1e-10));
    }

    #endregion

    #region End Tests

    [TestCase("Byte", "0, 255, 2", 128)]
    [TestCase("SByte", "-128, 127, 2", 128)]
    [TestCase("SByte", "0, 127, 100", 2)]
    [TestCase("Short", "0, 32767, 1000", 33)]
    [TestCase("UShort", "0, 65535, 40000", 2)]
    [TestCase("Int", "0, 2147483647, 1000000000", 3)]
    [TestCase("Int", "-2000000000, 2000000000, 1000000000", 4)]
    [TestCase("UInt", "0, 4294967295, 4000000000", 2)]
    [TestCase("Long", "-9000000000000000000, 9000000000000000000, 9000000000000000000", 2)]
    [TestCase("ULong", "0, 18446744073709551615, 10000000000000000000", 2)]
    public void ARangeAtTheEndOfItsTypeEndsTest(string type, string arguments, int count)
    {
        Assert.That(Values(type, arguments), Has.Count.EqualTo(count));
    }

    [TestCase("Float", "16777216, 16777220, 1")]
    [TestCase("Double", "10000000000000000, 10000000000000010, 0.5")]
    public void AStepThatIsLostInItsNumbersIsRefusedTest(string type, string arguments)
    {
        Assert.That(Refusal(type, arguments), Does.Contain("is lost in numbers as large"));
    }

    [TestCase("Int", "0, 2147483647")]
    [TestCase("Long", "0, 9000000000000000000")]
    [TestCase("Double", "0, 1, 0.000000001")]
    [TestCase("Decimal", "0, 79228162514264337593543950335, 0.0000000000000000000000000001")]
    public void ARangeThatWouldFillTheMemoryIsRefusedTest(string type, string arguments)
    {
        Assert.That(Refusal(type, arguments), Does.Contain("has more than 100000000 values"));
    }

    #endregion

    #region Limits Tests

    [Test]
    public void ARangeThatEndsWhereItStartsIsEmptyTest([Values("Byte", "SByte", "Short", "UShort", "Int", "UInt", "Long", "ULong", "Float", "Double", "Decimal")] string type)
    {
        Assert.That(Values(type, "3, 3"), Is.Empty);
        Assert.That(Values(type, "3, 3, 2"), Is.Empty);
    }

    [Test]
    public void AStepOfZeroIsNamedTest([Values("Byte", "Int", "ULong", "Float", "Double", "Decimal")] string type)
    {
        Assert.That(Refusal(type, "0, 5, 0"), Does.Contain("The step of a range must be above zero, got 0"));
    }

    [TestCase("Int", "0, 5, -1", "must be above zero, got -1")]
    [TestCase("Int", "5, 0", "must not be below its start, got 5 to 0")]
    [TestCase("Double", "1.5, 0.5", "must not be below its start, got 1.5 to 0.5")]
    public void AFallingRangeIsRefusedInWordsTest(string type, string arguments, string reason)
    {
        Assert.That(Refusal(type, arguments), Does.Contain(reason));
    }

    [TestCase("", "Int.Range(0, 10, 0.5)")]
    [TestCase("Long:step = 5;", "Int.Range(0, 10, step)")]
    [TestCase("", "Int.Range(0, 10, stpe)")]
    [TestCase("Int:step = 5;", "Double.Range(0, 10, step)")]
    public void AStepThatCannotBeReadIsNotTakenForOneTest(string declaration, string range)
    {
        var run = JobRun.OfBody($"{declaration}\nObject:r = {range};").Start().Finish();

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("Step"));
    }

    #endregion

    #region Tools

    private static JobRun Run(string type, string arguments)
    {
        var run = JobRun.OfBody($"{type}Collection:r = {type}.Range({arguments});").Start();

        // The range itself cannot be cancelled: a test of one that never ended would end with the run.
        return run.Finish();
    }

    private static IReadOnlyList<object?> Values(string type, string arguments)
    {
        var run = Run(type, arguments);

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);

        return ((System.Collections.IEnumerable)run["r"]!).Cast<object?>().ToList();
    }

    private static string Refusal(string type, string arguments)
    {
        var run = Run(type, arguments);

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));

        return run.Status.Message!;
    }

    private static string Text(IReadOnlyList<object?> values)
    {
        return string.Join(" ", values.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture)));
    }

    #endregion
}
