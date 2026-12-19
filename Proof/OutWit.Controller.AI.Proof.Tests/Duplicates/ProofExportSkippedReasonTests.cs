using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Duplicates;

/// <summary>
/// Why the pre-check left the repeated-entry rule out, as its verdict says: past the entries the
/// rule covers, a table its stated size made too small, a table whose looks cost too much; and no
/// reason when the rule ran over the whole export.
/// </summary>
[TestFixture]
public sealed class ProofExportSkippedReasonTests
{
    #region Tests

    [Test]
    public void AnExportTheRuleRanOverHasNoReasonTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();

        var verdict = ProofExportRuns.Check(bytes);

        ProofExportRuns.Accepted(verdict);
        Assert.That((verdict.DuplicatesChecked, verdict.DuplicatesSkippedReason), Is.EqualTo((true, (string?)null)));
    }

    [Test]
    public void PastTheEntriesTheRuleCoversTheReasonIsEntriesOverLimitTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();

        var verdict = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxDuplicateEntries = 3 });

        ProofExportRuns.Accepted(verdict);
        Assert.That((verdict.DuplicatesChecked, verdict.DuplicatesSkippedReason), Is.EqualTo((false, ProofRunWords.ENTRIES_OVER_LIMIT)));
    }

    [Test]
    public void AnExportLargerThanStatedFillsTheTableAndTheReasonIsTableFullTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();

        var verdict = ProofExportRuns.Check(bytes, new ProofExportExpectations { Bytes = 16 });

        ProofExportRuns.Accepted(verdict);
        Assert.That((verdict.DuplicatesChecked, verdict.DuplicatesSkippedReason), Is.EqualTo((false, ProofRunWords.TABLE_FULL)));
    }

    [Test]
    public void AnExportMadeToMakeTheTableSlowHasTheReasonProbeLimitTest()
    {
        // Every key in one place: the looks pass sixteen a key long before the table is full.
        var export = new ProofExportBuilder();
        for (var index = 0; index < 10_000; index++)
            export.Bvar((ulong)index);

        var bytes = export.ToBytes();
        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), ProofExportLimits.Default, null, CancellationToken.None, _ => 0, out var entries);

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That((verdict.DuplicatesChecked, verdict.DuplicatesSkippedReason), Is.EqualTo((false, ProofRunWords.PROBE_LIMIT)));
            Assert.That(entries.Keys, Is.LessThan(1_000), "the table was far from full");
        });
    }

    [Test]
    public void TheReasonsAreTheContractsWordsTest()
    {
        Assert.That(new[] { ProofRunWords.ENTRIES_OVER_LIMIT, ProofRunWords.TABLE_FULL, ProofRunWords.PROBE_LIMIT }, Is.EqualTo(ProofRunWords.DUPLICATES_SKIPPED_REASONS));
    }

    #endregion
}
