using System;
using System.Linq;
using NUnit.Framework;

namespace OutWit.Controller.Testing;

/// <summary>
/// Compares computed fields. A field of NaN must not pass for a right one: NUnit holds NaN equal to
/// NaN, and a norm that keeps the larger of two numbers skips it. So every comparison here first
/// asks whether the values are numbers at all.
/// </summary>
internal static class Fields
{
    #region Functions

    /// <summary>The field is the expected one, bit for bit, and made of finite numbers.</summary>
    /// <param name="actual">The field.</param>
    /// <param name="expected">What it must be.</param>
    /// <param name="what">What the message calls it.</param>
    public static void AreTheSame(double[] actual, double[] expected, string what)
    {
        AreFinite(actual, what);
        Assert.That(actual, Is.EqualTo(expected), what);
    }

    /// <summary>The field is the expected one within a part of the expected one's largest value.</summary>
    /// <param name="actual">The field.</param>
    /// <param name="expected">What it must be.</param>
    /// <param name="tolerance">The part, for example 1e-9.</param>
    /// <param name="what">What the message calls it.</param>
    public static void AreClose(double[] actual, double[] expected, double tolerance, string what)
    {
        AreFinite(actual, what);
        AreFinite(expected, $"what {what} is compared with");
        Assert.That(actual, Has.Length.EqualTo(expected.Length), what);

        double scale = expected.Max(double.Abs);
        Assert.That(scale, Is.Positive, $"what {what} is compared with is zero everywhere");

        double difference = actual.Zip(expected, (left, right) => double.Abs(left - right)).Max();
        TestContext.Out.WriteLine($"{what}: {difference / scale:E3} of the largest value");

        Assert.That(difference / scale, Is.LessThanOrEqualTo(tolerance), what);
    }

    /// <summary>The field has values, and all of them are finite numbers.</summary>
    /// <param name="values">The field.</param>
    /// <param name="what">What the message calls it.</param>
    public static void AreFinite(double[] values, string what)
    {
        Assert.That(values, Is.Not.Empty, what);

        int broken = Array.FindIndex(values, value => !double.IsFinite(value));
        if (broken >= 0)
            Assert.Fail($"{what}: value {broken} of {values.Length} is {values[broken]}.");
    }

    #endregion
}
