using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export.Real;

/// <summary>
/// The export of all of Mathlib at v4.36.0: the largest closure a project on that revision can
/// carry, 6.3 GB in 112 million lines. Every line and every number literal of the library is
/// read, so the bounds of the pre-check are held against the whole library and not against a
/// sample of it. The export takes 14 GB to make, so only the job somebody starts by hand makes
/// it; elsewhere the test is skipped.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
[NonParallelizable]
public sealed class ProofExportMathlibTests
{
    #region Constants

    /// <summary>The category of the test that needs the export of all of Mathlib.</summary>
    public const string CATEGORY = "Mathlib";

    private const long LINES = 112_081_718;

    /// <summary>The longest line without its line feed (2,713,224 bytes with it).</summary>
    private const int LONGEST_LINE = 2_713_223;

    #endregion

    #region Export Tests

    [Test]
    public void AllOfMathlibIsWithinTheBoundsTest()
    {
        var pins = ProofExportData.Pins();

        var verdict = ProofExportRealTests.Read("MATHLIB", out var elapsed, out var allocated, out var entries);

        TestContext.Out.WriteLine($"memory: {allocated / 1_000_000} MB allocated by the run (the table {entries.Slots * ProofExportTable.SLOT_BYTES / 1_000_000} MB)");
        ProofExportRuns.Hold(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED), $"line {verdict.Line}: {verdict.Reason}");
            Assert.That(verdict.Sha256, Is.EqualTo(pins["MATHLIB_SHA256"]), "the export is the pinned one");
            Assert.That(verdict.Bytes, Is.EqualTo(long.Parse(pins["MATHLIB_BYTES"])));
            Assert.That(verdict.Lines, Is.EqualTo(LINES));
            Assert.That(verdict.LongestLine, Is.EqualTo(LONGEST_LINE));
            Assert.That(verdict.LargestLiteralDigits, Is.LessThanOrEqualTo(ProofExportLimits.LITERAL_DIGITS));
            Assert.That(verdict.DeepestTerm, Is.LessThanOrEqualTo(ProofExportLimits.TERM_DEPTH));
            Assert.That(verdict.DuplicatesChecked, Is.True, "112 million entries are within the 128 million the repeated-entry rule covers");
            Assert.That(elapsed, Is.LessThan(TimeSpan.FromMinutes(6)));
        });
    }

    #endregion
}
