using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The command line of a program on Windows: the program in quotes; an argument as it is when it needs
/// no quotes, quoted when it is empty or holds a space, a tab, a line feed, a vertical tab or a quote;
/// inside quotes a quote escaped, and the backslashes before a quote or before the closing quote doubled,
/// any other backslash left as it is.
/// </summary>
[TestFixture]
public sealed class ProofProcessCommandLineTests
{
    #region Quote Tests

    [Test]
    public void TheProgramIsQuotedAndAPlainArgumentIsNotTest()
    {
        var line = ProofProcessCommandLine.Of(@"C:\Program Files\lean\bin\lake.exe", ["comparator", "--config", "comparator.json"]);

        Assert.That(line, Is.EqualTo("\"C:\\Program Files\\lean\\bin\\lake.exe\" comparator --config comparator.json"));
    }

    [Test]
    public void AQuotedProgramIsNotQuotedTwiceTest()
    {
        Assert.That(ProofProcessCommandLine.Of("\"C:\\a b\\x.exe\"", []), Is.EqualTo("\"C:\\a b\\x.exe\""));
    }

    [TestCase("", "\"\"")]
    [TestCase("a b", "\"a b\"")]
    [TestCase("a\tb", "\"a\tb\"")]
    [TestCase("a\nb", "\"a\nb\"")]
    [TestCase("a\vb", "\"a\vb\"")]
    public void AnArgumentThatNeedsQuotesIsQuotedTest(string argument, string written)
    {
        Assert.That(ProofProcessCommandLine.Of("x", [argument]), Is.EqualTo("\"x\" " + written));
    }

    [TestCase(@"C:\a\b", @"C:\a\b")]
    [TestCase(@"a\\b", @"a\\b")]
    public void BackslashesWithoutQuotesAreLeftAsTheyAreTest(string argument, string written)
    {
        Assert.That(ProofProcessCommandLine.Of("x", [argument]), Is.EqualTo("\"x\" " + written));
    }

    #endregion

    #region Escape Tests

    [TestCase("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [TestCase("\"", "\"\\\"\"")]
    public void AQuoteIsEscapedTest(string argument, string written)
    {
        Assert.That(ProofProcessCommandLine.Of("x", [argument]), Is.EqualTo("\"x\" " + written));
    }

    [TestCase("a\\\"b", "\"a\\\\\\\"b\"")]
    [TestCase("a\\\\\"b", "\"a\\\\\\\\\\\"b\"")]
    public void BackslashesBeforeAQuoteAreDoubledTest(string argument, string written)
    {
        Assert.That(ProofProcessCommandLine.Of("x", [argument]), Is.EqualTo("\"x\" " + written));
    }

    [TestCase("C:\\a b\\", "\"C:\\a b\\\\\"")]
    [TestCase("a b\\\\", "\"a b\\\\\\\\\"")]
    public void BackslashesBeforeTheClosingQuoteAreDoubledTest(string argument, string written)
    {
        Assert.That(ProofProcessCommandLine.Of("x", [argument]), Is.EqualTo("\"x\" " + written));
    }

    [Test]
    public void BackslashesInsideQuotesBeforeAnotherCharacterAreLeftTest()
    {
        Assert.That(ProofProcessCommandLine.Of("x", ["a b\\c"]), Is.EqualTo("\"x\" \"a b\\c\""));
    }

    #endregion
}
