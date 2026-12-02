using OutWit.Controller.AI.Proof.Lean;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofLeanFixtures;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// The lines of <c>lean --json</c>, read within bounds: messages kept by what they are, every
/// line that opens an object and is no message counted as unreadable, every other line counted
/// as foreign, the report's place kept apart, and nothing a line holds makes the reader throw.
/// </summary>
[TestFixture]
public sealed class ProofLeanOutputTests
{
    #region Read Tests

    [Test]
    public void MessagesAreCountedBySeverityAndErrorsKeptTest()
    {
        var output = Read(SorryWarning(), Error(SOLUTION_LINE, "linarith failed"), Message("information", SOLUTION_LINE, 2, "Try this: ring"), Report());

        Assert.Multiple(() =>
        {
            Assert.That(output.Errors, Is.EqualTo(1));
            Assert.That(output.Warnings, Is.EqualTo(1));
            Assert.That(output.Informations, Is.EqualTo(2));
            Assert.That(output.ErrorMessages.Single().Line, Is.EqualTo(SOLUTION_LINE));
            Assert.That(output.ErrorMessages.Single().Column, Is.EqualTo(2));
            Assert.That(output.ErrorMessages.Single().FileName, Is.EqualTo(FILE));
            Assert.That(output.ErrorMessages.Single().Order, Is.EqualTo(1));
            Assert.That(output.Candidates, Is.EqualTo(1));
            Assert.That(output.ReportTexts.Single(), Is.EqualTo(ReportText()));
            Assert.That(output.Unreadable + output.Foreign, Is.Zero);
        });
    }

    [Test]
    public void TheBudgetSentenceIsSeenAnywhereInTheWholeTextTest()
    {
        var text = new string('x', ProofLeanOutput.TEXT_CAP * 2) + " maximum number of heartbeats (200000) has been reached";
        var output = Read(Error(SOLUTION_LINE, text), Error(SOLUTION_LINE, "maximum recursion depth has been reached"));

        Assert.Multiple(() =>
        {
            Assert.That(output.ErrorMessages[0].IsBudget, Is.True);
            Assert.That(output.ErrorMessages[0].Text, Has.Length.EqualTo(ProofLeanOutput.TEXT_CAP));
            Assert.That(output.ErrorMessages[1].IsBudget, Is.False);
        });
    }

    [Test]
    public void AnErrorIsKeptNormalisedBeforeItIsCutTest()
    {
        var roots = Proof.Check.ProofCheckRoots.Of("/work/items/n-1", ["/work/lean/mathlib"], "/work/lean/toolchain", ["/home/someone"]);
        var text = "unknown module prefix 'X'\n\nNo directory 'X' or file 'X.olean' in the search path entries:\n/work/lean/toolchain/lib/lean\n/work/lean/mathlib/.lake/build/lib/lean\n"
            + "/home/someone/cache/lib\n/opt/elsewhere/lib\n" + new string('w', 2 * ProofLeanOutput.TEXT_CAP);
        var output = new ProofLeanOutput(REPORT_LINE, roots);
        output.Line(Error(1, text));

        var kept = output.ErrorMessages.Single().Text;
        Assert.Multiple(() =>
        {
            Assert.That(kept, Does.StartWith("unknown module prefix 'X'\n\nNo directory 'X' or file 'X.olean' in the search path entries:\n<toolchain>/lib/lean\n<profile>/.lake/build/lib/lean\n<home>/cache/lib\nlib\nwww"));
            Assert.That(kept, Has.Length.EqualTo(ProofLeanOutput.TEXT_CAP));
            Assert.That(kept, Does.Not.Contain("someone").And.Not.Contain("/work/"));
        });
    }

    [Test]
    public void AMessageWithoutAnEndIsReadTest()
    {
        var output = Read("{\"severity\":\"error\",\"pos\":{\"line\":11,\"column\":0},\"endPos\":null,\"data\":\"unsolved goals\",\"fileName\":\"item.lean\"}");

        Assert.Multiple(() =>
        {
            Assert.That(output.Errors, Is.EqualTo(1));
            Assert.That(output.ErrorMessages.Single().EndLine, Is.Zero);
        });
    }

    [Test]
    public void BlankLinesAreSkippedTest()
    {
        var output = Read("", "   ", Report());

        Assert.That(output.Unreadable + output.Foreign, Is.Zero);
    }

    #endregion

    #region Refusal Tests

    [TestCase("{")]
    [TestCase("{}")]
    [TestCase("{\"severity\":\"fatal\",\"pos\":{\"line\":1,\"column\":0},\"data\":\"x\"}")]
    [TestCase("{\"severity\":\"error\",\"pos\":{\"line\":0,\"column\":0},\"data\":\"x\"}")]
    [TestCase("{\"severity\":\"error\",\"pos\":{\"line\":1,\"column\":-1},\"data\":\"x\"}")]
    [TestCase("{\"severity\":\"error\",\"pos\":{\"line\":1.5,\"column\":0},\"data\":\"x\"}")]
    [TestCase("{\"severity\":\"error\",\"pos\":{\"line\":1},\"data\":\"x\"}")]
    [TestCase("{\"severity\":\"error\",\"pos\":{\"line\":1,\"column\":0},\"data\":7}")]
    [TestCase("{\"severity\":\"error\",\"data\":\"x\"}")]
    [TestCase("{\"severity\":\"error\",\"pos\":{\"line\":99999999999,\"column\":0},\"data\":\"x\"}")]
    public void ALineThatOpensAnObjectAndIsNoMessageIsUnreadableTest(string line)
    {
        var output = Read(line);

        Assert.Multiple(() =>
        {
            Assert.That(output.Unreadable, Is.EqualTo(1));
            Assert.That(output.Errors + output.Warnings + output.Informations, Is.Zero);
        });
    }

    [Test]
    public void DeepNestingIsUnreadableAndNeverThrowsTest()
    {
        var output = Read("{\"a\":" + new string('[', 100_000) + new string(']', 100_000) + "}");

        Assert.That(output.Unreadable, Is.EqualTo(1));
    }

    [TestCase("PANIC at Lean.Foo")]
    [TestCase("[1, 2]")]
    [TestCase("accepted")]
    public void ALineThatOpensNoObjectIsForeignTest(string line)
    {
        var output = Read(line);

        Assert.Multiple(() =>
        {
            Assert.That(output.Foreign, Is.EqualTo(1));
            Assert.That(output.Unreadable, Is.Zero);
        });
    }

    [Test]
    public void TheReportsPlaceIsTheFirstColumnOfItsLineOnlyTest()
    {
        var output = Read(
            Message("information", REPORT_LINE, 1, ReportText()),
            Message("information", REPORT_LINE - 1, 0, ReportText()),
            Message("warning", REPORT_LINE, 0, ReportText()));

        Assert.That(output.Candidates, Is.Zero);
    }

    [Test]
    public void ErrorsAndReportTextsAreKeptWithinTheirBoundsTest()
    {
        var lines = Enumerable.Repeat(Error(SOLUTION_LINE, "x"), ProofLeanOutput.ERROR_CAP + 5)
            .Concat(Enumerable.Repeat(Report(), ProofLeanOutput.CANDIDATE_CAP + 3)).ToArray();
        var output = Read(lines);

        Assert.Multiple(() =>
        {
            Assert.That(output.Errors, Is.EqualTo(ProofLeanOutput.ERROR_CAP + 5));
            Assert.That(output.ErrorMessages, Has.Count.EqualTo(ProofLeanOutput.ERROR_CAP));
            Assert.That(output.Candidates, Is.EqualTo(ProofLeanOutput.CANDIDATE_CAP + 3));
            Assert.That(output.ReportTexts, Has.Count.EqualTo(ProofLeanOutput.CANDIDATE_CAP));
        });
    }

    [Test]
    public void AReportPastItsBoundIsCutTest()
    {
        var output = Read(Message("information", REPORT_LINE, 0, new string('y', ProofLeanOutput.REPORT_CAP + 10)));

        Assert.That(output.ReportTexts.Single(), Has.Length.EqualTo(ProofLeanOutput.REPORT_CAP));
    }

    [Test]
    public void AnOverlongLineIsCountedTest()
    {
        var output = Read();
        output.Overlong(10 << 20);

        Assert.That(output.OverlongLines, Is.EqualTo(1));
    }

    #endregion
}
