using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// Exports that are well formed are accepted, and the verdict counts what the builder that wrote
/// them counted on its own.
/// </summary>
[TestFixture]
public sealed class ProofExportAcceptTests
{
    #region Accept Tests

    [Test]
    public void TheBaseIsAcceptedWithTheCountsOfItsBuilderTest()
    {
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();

        var verdict = ProofExportRuns.Check(export, [.. ProofExportSample.THEOREMS]);

        ProofExportRuns.Accepted(verdict);
        HoldCounts(verdict, export, bytes);
        Assert.That(verdict.Theorems, Is.EqualTo(3));
        Assert.That(verdict.LargestLiteralDigits, Is.EqualTo(3), "the literal 377");
    }

    [Test]
    public void AnExportOfEveryOtherShapeIsAcceptedTest()
    {
        var export = ProofExportSample.Other();
        var bytes = export.ToBytes();

        var verdict = ProofExportRuns.Check(export, "\u03b1.theorem");

        ProofExportRuns.Accepted(verdict);
        HoldCounts(verdict, export, bytes);
        Assert.That(verdict.LargestLiteralDigits, Is.EqualTo(30));
    }

    [Test]
    public void TheSmallestExportIsAcceptedTest()
    {
        var export = ProofExportSample.Tiny();

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Lines, Is.EqualTo(4), "the meta line, a name, a sort, an axiom");
            Assert.That(verdict.Names, Is.EqualTo(2), "the anonymous name and one more");
            Assert.That(verdict.Levels, Is.EqualTo(1), "the level zero alone");
            Assert.That(verdict.Expressions, Is.EqualTo(1));
            Assert.That(verdict.Constants, Is.EqualTo(1));
            Assert.That(verdict.Theorems, Is.Zero);
            Assert.That(verdict.DeepestTerm, Is.EqualTo(1));
            Assert.That(verdict.LargestLiteralDigits, Is.Zero);
        });
    }

    [Test]
    public void AMetaLineAloneIsAnExportOfNothingTest()
    {
        var verdict = ProofExportRuns.Check(new ProofExportBuilder());

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Lines, Is.EqualTo(1));
            Assert.That(verdict.Names, Is.EqualTo(1));
            Assert.That(verdict.Levels, Is.EqualTo(1));
            Assert.That(verdict.Expressions, Is.Zero);
            Assert.That(verdict.DeepestTerm, Is.Zero);
            Assert.That(verdict.DuplicatesChecked, Is.True);
        });
    }

    [Test]
    public void BlanksBetweenTheTokensOfALineChangeNothingTest()
    {
        // JSON allows blanks between tokens, every reader of JSON reads them alike, and an entry
        // is compared by what it holds: the blanks are no part of it.
        var export = ProofExportSample.Base().Export;
        var plain = ProofExportRuns.Check(export, [.. ProofExportSample.THEOREMS]);
        for (var index = 1; index < export.Lines.Count; index++)
            export.Lines[index] = export.Lines[index].Replace(":", " : ").Replace(",", " ,\t") + " \r";

        var spaced = ProofExportRuns.Check(export, [.. ProofExportSample.THEOREMS]);

        ProofExportRuns.Accepted(spaced);
        Assert.Multiple(() =>
        {
            Assert.That(spaced.Names, Is.EqualTo(plain.Names));
            Assert.That(spaced.Expressions, Is.EqualTo(plain.Expressions));
            Assert.That(spaced.Constants, Is.EqualTo(plain.Constants));
            Assert.That(spaced.DeepestTerm, Is.EqualTo(plain.DeepestTerm));
        });
    }

    #endregion

    #region Tools

    private static void HoldCounts(ProofExportCheckData verdict, ProofExportBuilder export, byte[] bytes)
    {
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Lines, Is.EqualTo(export.Lines.Count));
            Assert.That(verdict.Names, Is.EqualTo(export.NextName));
            Assert.That(verdict.Levels, Is.EqualTo(export.NextLevel));
            Assert.That(verdict.Expressions, Is.EqualTo(export.NextExpression));
            Assert.That(verdict.Constants, Is.EqualTo(export.Constants));
            Assert.That(verdict.Theorems, Is.EqualTo(export.Theorems));
            Assert.That(verdict.LongestLine, Is.EqualTo(export.Lines.Max(line => System.Text.Encoding.UTF8.GetByteCount(line))));
            Assert.That(verdict.LargestLiteralDigits, Is.EqualTo(export.LargestLiteral));
            Assert.That(verdict.DeepestTerm, Is.EqualTo(export.Deepest));
            Assert.That(verdict.DuplicatesChecked, Is.True);
            Assert.That(verdict.Bytes, Is.EqualTo(bytes.Length));
            Assert.That(verdict.Sha256, Is.EqualTo(ProofExportRuns.Sha256(bytes)));
            Assert.That(verdict.Line, Is.Zero);
            Assert.That(verdict.Reason, Is.Empty);
        });
    }

    #endregion
}
