using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export.Real;

/// <summary>
/// The export of all of Mathlib at v4.36.0: the largest closure a project on that revision can
/// carry, 6.3 GB in 112 million lines. Every line and every number literal of the library is
/// read, so the bounds of the pre-check are held against the whole library and not against a
/// sample of it: its largest number literal has 1,085 digits where 100,000 are allowed, its
/// deepest term is 1,221 where 16,384 are allowed, its longest line 2.7 MB of 16 MiB. The export
/// takes 14 GB to make, so only the job somebody starts by hand makes it; elsewhere the test is
/// skipped.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
[NonParallelizable]
public sealed class ProofExportMathlibTests
{
    #region Constants

    /// <summary>The category of the test that needs the export of all of Mathlib.</summary>
    public const string CATEGORY = "Mathlib";

    /// <summary>What the pre-check counted when it first read the export (the longest line without its line feed).</summary>
    private static readonly ProofExportCheckData MATHLIB = new()
    {
        Lines = 112_081_718, Names = 4_273_915, Levels = 48_247, Expressions = 107_037_712, Constants = 739_167, Theorems = 524_582, LongestLine = 2_713_223, DeepestTerm = 1_221,
        LargestLiteralDigits = 1_085
    };

    #endregion

    #region Export Tests

    [Test]
    public void AllOfMathlibIsWithinTheBoundsTest()
    {
        var verdict = ProofExportRealTests.Read("MATHLIB", out var elapsed, out var allocated, out var entries);

        TestContext.Out.WriteLine($"memory: {allocated / 1_000_000} MB allocated by the run (the table {entries.Slots * ProofExportTable.SLOT_BYTES / 1_000_000} MB)");
        ProofExportRealTests.Hold(verdict, "MATHLIB", MATHLIB, literal: true);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.LargestLiteralDigits, Is.LessThan(ProofExportLimits.LITERAL_DIGITS / 10), "the bound on a literal stands far above the library");
            Assert.That(verdict.DeepestTerm, Is.LessThan(ProofExportLimits.TERM_DEPTH / 10), "and so does the bound on a term's depth");
            Assert.That(verdict.LongestLine, Is.LessThan(ProofExportLimits.LINE_BYTES / 4), "and on a line");
            Assert.That(elapsed, Is.LessThan(TimeSpan.FromMinutes(4)));
        });
    }

    #endregion
}
