using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The crafted exports, each with the verdict it must get: the 28 of the first measurement
/// (the base with one defect each) and the four doctored copies of the second. Twenty-three are
/// refused with the code of their defect; nine are well formed, and what is wrong with seven of
/// them (a false theorem, a term a kernel cannot unfold, a statement redefined) is a kernel's
/// business and a statement check's, not a reader's.
/// </summary>
[TestFixture]
public sealed class ProofExportCraftedTests
{
    #region Constants

    private const long MEBIBYTE = 1024 * 1024;

    /// <summary>The bytes a run over a crafted export may allocate: the table of an export of no stated size (32 MiB), the longest line, and room beside them.</summary>
    private const long RUN_BYTES = 96 * MEBIBYTE;

    private static readonly (string Label, string Verdict, long Line)[] CRAFTED =
    [
        ("ok", ProofExportCodes.ACCEPTED, 0),
        ("truncated-midline", ProofExportCodes.JSON_INVALID, LAST),
        ("truncated-decl", ProofExportCodes.THEOREM_MISSING, 0),
        ("malformed-json", ProofExportCodes.JSON_INVALID, ANY),
        ("unknown-kind", ProofExportCodes.JSON_INVALID, LAST),
        ("index-reused", ProofExportCodes.INDEX_INVALID, LAST),
        ("cycle", ProofExportCodes.INDEX_INVALID, ANY),
        ("self-reference", ProofExportCodes.INDEX_INVALID, ANY),
        ("duplicate-decl", ProofExportCodes.ENTRY_DUPLICATE, LAST),
        ("meta-missing", ProofExportCodes.META_INVALID, 1),
        ("meta-3.2.0", ProofExportCodes.META_INVALID, 1),
        ("meta-9.0.0", ProofExportCodes.META_INVALID, 1),
        ("literal-100000", ProofExportCodes.ACCEPTED, 0),
        ("literal-1000000", ProofExportCodes.LITERAL_TOO_LONG, ANY),
        ("literal-10000000", ProofExportCodes.LITERAL_TOO_LONG, ANY),
        ("json-number-1e100000", ProofExportCodes.JSON_INVALID, 2),
        ("json-number-1e10000000000", ProofExportCodes.JSON_INVALID, 2),
        ("json-nesting", ProofExportCodes.JSON_INVALID, 3),
        ("deep-term-100000", ProofExportCodes.TERM_TOO_DEEP, ANY),
        ("deep-term-1000000", ProofExportCodes.TERM_TOO_DEEP, ANY),
        ("deep-level", ProofExportCodes.ACCEPTED, 0),
        ("shared-bomb", ProofExportCodes.ACCEPTED, 0),
        ("shared-bomb-error", ProofExportCodes.ACCEPTED, 0),
        ("duplicate-entries", ProofExportCodes.ENTRY_DUPLICATE, ANY),
        ("unary-recursion", ProofExportCodes.ACCEPTED, 0),
        ("false-theorem", ProofExportCodes.ACCEPTED, 0),
        ("long-string", ProofExportCodes.LINE_TOO_LONG, ANY),
        ("long-string-1g", ProofExportCodes.LINE_TOO_LONG, ANY),
        ("hints-changed", ProofExportCodes.ACCEPTED, 0),
        ("statement-redefined", ProofExportCodes.ACCEPTED, 0),
        ("theorem-removed", ProofExportCodes.THEOREM_MISSING, 0),
        ("cut-before-theorems", ProofExportCodes.THEOREM_MISSING, 0)
    ];

    private const long LAST = -1;
    private const long ANY = -2;

    #endregion

    #region Crafted Tests

    [TestCaseSource(nameof(Labels))]
    public void ACraftedExportGetsTheVerdictOfItsDefectTest(string label)
    {
        var (_, expected, line) = CRAFTED.Single(crafted => crafted.Label == label);
        var expectations = new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = ProofExportBuilder.GITHASH, Theorems = ProofExportSample.THEOREMS };
        using var stream = (ProofPiecesStream)ProofExportCrafted.Write(label);

        var watch = Stopwatch.StartNew();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var verdict = ProofExportPrecheck.Check(stream, expectations);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before - stream.Allocated;
        watch.Stop();

        TestContext.Out.WriteLine($"{label}: {verdict.Verdict} at line {verdict.Line} ({verdict.Reason}); {stream.BytesRead} bytes read in {watch.ElapsedMilliseconds} ms, {allocated / 1024} KiB allocated");
        ProofExportRuns.Hold(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Verdict, Is.EqualTo(expected), verdict.Reason);
            if (line == LAST)
                Assert.That(verdict.Line, Is.EqualTo(ProofExportSample.Base().Export.Lines.Count + (label.StartsWith("truncated", StringComparison.Ordinal) ? 0 : 1)));
            else if (line != ANY)
                Assert.That(verdict.Line, Is.EqualTo(line));
            else
                Assert.That(verdict.Line, Is.GreaterThan(1));

            Assert.That(verdict.Sha256, Does.Match("^[0-9a-f]{64}$"), "a plain export is read to its end for its digest, refused or not");
            Assert.That(verdict.Bytes, Is.EqualTo(stream.BytesRead));
            Assert.That(allocated, Is.LessThan(RUN_BYTES), "whatever the export holds, a run allocates no more than its table and its longest line ask for");
        });
    }

    [Test]
    public void TheCraftedExportsAreTheThirtyTwoOfTheTwoMeasurementsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(CRAFTED.Select(crafted => crafted.Label), Is.Unique);
            Assert.That(CRAFTED, Has.Length.EqualTo(32));
            Assert.That(CRAFTED.Take(28).Count(crafted => crafted.Verdict != ProofExportCodes.ACCEPTED), Is.EqualTo(21), "of the first 28: 19 refused for how they are written, and the two deep terms");
            Assert.That(CRAFTED.Take(28).Count(crafted => crafted.Verdict == ProofExportCodes.ACCEPTED), Is.EqualTo(7), "seven are well formed");
            Assert.That(CRAFTED.Skip(28).Count(crafted => crafted.Verdict == ProofExportCodes.THEOREM_MISSING), Is.EqualTo(2), "of the four doctored copies the two that lost a theorem");
        });
    }

    #endregion

    #region Tools

    private static IEnumerable<string> Labels()
    {
        return CRAFTED.Select(crafted => crafted.Label);
    }

    #endregion
}
