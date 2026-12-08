using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// What a run of the pre-check keeps whatever the export: one pass over a stream that cannot
/// seek, the same verdict however the bytes arrive, a memory that is decided before the first
/// entry is read and taken no sooner, cancellation and progress, and a stream that stays the
/// caller's.
/// </summary>
[TestFixture]
public sealed class ProofExportRunTests
{
    #region Constants

    private const long KIBIBYTE = 1024;
    private const long MEBIBYTE = 1024 * KIBIBYTE;
    private const long GIBIBYTE = 1024 * MEBIBYTE;

    /// <summary>What a run allocates whatever the export's size: its line buffer (64 KiB, then 1 MiB), its small objects.</summary>
    private const long FIXED_BYTES = 2 * MEBIBYTE;

    /// <summary>The lists of a run grow a block of 64 KiB at a time.</summary>
    private const long BLOCK_BYTES = 64 * KIBIBYTE;

    /// <summary>What a run keeps of every name for the axioms used: where its prefix is and where its part's text starts.</summary>
    private const long NAME_BYTES = 12;

    /// <summary>The longest part of a name of the large exports here, in bytes.</summary>
    private const long NAME_TEXT_BYTES = 16;

    /// <summary>The first blocks of what a run keeps of the names: the prefixes, the starts, the texts and the two marks.</summary>
    private const long NAME_BLOCKS_BYTES = 160 * KIBIBYTE;

    #endregion

    #region Stream Tests

    [Test]
    public void TheSameBytesGiveTheSameVerdictHoweverTheyArriveTest()
    {
        var bytes = Large(20_000).ToBytes();
        var expectations = ProofExportRuns.Expect(bytes, "chain.end");

        var whole = ProofExportPrecheck.Check(new MemoryStream(bytes), expectations);
        var byteByByte = ProofExportPrecheck.Check(new ProofPiecesStream(bytes, seed: 1, mostBytes: 1), expectations);
        var pieces = ProofExportPrecheck.Check(new ProofPiecesStream(bytes, seed: 2, mostBytes: 5_000), expectations);
        var blob = ProofExportZstdTests.Compress(bytes, 3);
        var compressed = ProofExportZstd.Check(new ProofPiecesStream(blob, seed: 3, mostBytes: 1), expectations);
        var compressedWhole = ProofExportZstd.Check(new MemoryStream(blob), expectations);

        ProofExportRuns.Accepted(whole);
        Assert.Multiple(() =>
        {
            Assert.That(byteByByte.Is(whole), Is.True);
            Assert.That(pieces.Is(whole), Is.True);
            Assert.That(compressed.Is(compressedWhole), Is.True);
            Assert.That(whole.Expressions, Is.EqualTo(20_000 + 2));
        });
    }

    [Test]
    public void TheStreamIsReadOnceForwardAndStaysOpenTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var stream = new ProofPiecesStream(bytes, seed: 4);

        var verdict = ProofExportPrecheck.Check(stream, ProofExportRuns.Expect(bytes));

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(stream.BytesRead, Is.EqualTo(bytes.Length));
            Assert.That(stream.Closed, Is.False, "the stream is the caller's");
        });
    }

    [Test]
    public void WhatTheCallersStreamThrowsIsPassedOnTest()
    {
        // A stream that breaks says nothing about the export: no verdict is made of it.
        var bytes = Large(5_000).ToBytes();
        var blob = ProofExportZstdTests.Compress(bytes, 3);

        Assert.Multiple(() =>
        {
            Assert.Throws<IOException>(() => ProofExportPrecheck.Check(new ProofPiecesStream(bytes, seed: 5) { FailAt = bytes.Length / 2 }, ProofExportRuns.Expect(bytes)));
            Assert.Throws<IOException>(() => ProofExportZstd.Check(new ProofPiecesStream(blob, seed: 6) { FailAt = blob.Length / 2 }, ProofExportRuns.Expect(bytes)));
            Assert.Throws<IOException>(() => ProofExportPrecheck.ReadMeta(new ProofPiecesStream(bytes, seed: 7) { FailAt = 0 }, ProofExportRuns.Expect(bytes)));
            Assert.Throws<ArgumentNullException>(() => ProofExportPrecheck.Check(null!, new ProofExportExpectations()));
            Assert.Throws<ArgumentNullException>(() => ProofExportPrecheck.Check(new MemoryStream(), null!));
            Assert.Throws<ArgumentNullException>(() => ProofExportZstd.Check(null!, new ProofExportExpectations()));
            Assert.Throws<ArgumentNullException>(() => ProofExportZstd.ReadMeta(new MemoryStream(), null!));
        });
    }

    #endregion

    #region Cancellation And Progress Tests

    [Test]
    public void ACancelledRunEndsWithoutAVerdictTest()
    {
        var bytes = Large(50_000).ToBytes();
        var blob = ProofExportZstdTests.Compress(bytes, 3);
        using var already = new CancellationTokenSource();
        already.Cancel();
        using var midway = new CancellationTokenSource();
        long seen = 0;

        Assert.Multiple(() =>
        {
            Assert.Throws<OperationCanceledException>(() => ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), cancellation: already.Token));
            Assert.Throws<OperationCanceledException>(() => ProofExportZstd.Check(new MemoryStream(blob), ProofExportRuns.Expect(bytes), cancellation: already.Token));
            Assert.Throws<OperationCanceledException>(() => ProofExportPrecheck.ReadMeta(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), cancellation: already.Token));
            Assert.Throws<OperationCanceledException>(() => ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), progress: read =>
            {
                seen = read;
                midway.Cancel();
            }, cancellation: midway.Token));
            Assert.That(seen, Is.GreaterThan(0).And.LessThan(bytes.Length), "the run stopped at the next block");
        });
    }

    [Test]
    public void ProgressIsTheBytesReadFromTheCallersStreamTest()
    {
        var bytes = Large(50_000).ToBytes();
        var blob = ProofExportZstdTests.Compress(bytes, 3);
        var plain = new List<long>();
        var compressed = new List<long>();

        ProofExportRuns.Accepted(ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), progress: plain.Add));
        ProofExportRuns.Accepted(ProofExportZstd.Check(new MemoryStream(blob), ProofExportRuns.Expect(bytes), progress: compressed.Add));

        Assert.Multiple(() =>
        {
            Assert.That(plain, Is.Ordered.Ascending.And.Unique);
            Assert.That(plain, Has.Count.GreaterThan(1));
            Assert.That(plain[^1], Is.EqualTo(bytes.Length));
            Assert.That(compressed, Is.Ordered.Ascending.And.Unique);
            Assert.That(compressed[^1], Is.EqualTo(blob.Length), "of a compressed export: the compressed bytes");
        });
    }

    #endregion

    #region Memory Tests

    [Test]
    public void AnAcceptedRunAllocatesItsTableTwoBytesAnEntryTheNamesAndNothingThatGrowsBesideTest()
    {
        // 200,000 expressions and 100,000 names. What the run may allocate is known before it
        // starts: the table from the stated size, two bytes for every expression and for every
        // name (in blocks), what it keeps of every name for the axioms used (twelve bytes and the
        // part's text, in blocks), and a fixed amount beside them.
        var export = Large(200_000, names: 100_000);
        var bytes = export.ToBytes();
        var expectations = ProofExportRuns.Expect(bytes, "chain.end");
        var table = ProofExportTable.SlotsFor(bytes.Length, ProofExportLimits.DUPLICATE_ENTRIES) * ProofExportTable.SLOT_BYTES;
        var lists = 2 * (export.NextExpression + export.NextName) + 2 * BLOCK_BYTES + Names(export);
        ProofExportPrecheck.Check(new MemoryStream(bytes), expectations);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), expectations);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        TestContext.Out.WriteLine($"{bytes.Length} bytes, {verdict.Lines} lines: {allocated} bytes allocated; the table {table}, the lists {lists}, fixed {FIXED_BYTES}");
        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.DuplicatesChecked, Is.True);
            Assert.That(allocated, Is.LessThan(table + lists + FIXED_BYTES));
            Assert.That(allocated, Is.GreaterThan(table), "the table is allocated whole, at the first entry");
        });
    }

    [Test]
    public void AnExportRefusedAtItsFirstLineAllocatesNoTableTest()
    {
        // The stated size is the caller's word, and 16 GiB asks for the largest table there is
        // (1.5 GB). A first line that is no meta line must not cost it: the table is made when
        // the first entry is read, which is after the meta line was accepted.
        const string anotherBuild = "0000000000000000000000000000000000000000";
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var blob = ProofExportZstdTests.Compress(bytes, 3);
        var small = new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = anotherBuild, Bytes = bytes.Length };
        var stated = new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = anotherBuild, Bytes = 16 * GIBIBYTE };
        var table = ProofExportTable.SlotsFor(stated.Bytes, ProofExportLimits.DUPLICATE_ENTRIES) * ProofExportTable.SLOT_BYTES;
        Assert.That(table, Is.GreaterThan(GIBIBYTE));
        ProofExportPrecheck.Check(new MemoryStream(bytes), small);
        ProofExportZstd.Check(new MemoryStream(blob), small);
        ProofExportZstd.Check(new MemoryStream(bytes), small);

        // One after the other, each held to its bound before the next runs.
        var plain = Measure(() => ProofExportPrecheck.Check(new MemoryStream(bytes), stated), "plain");
        var compressed = Measure(() => ProofExportZstd.Check(new MemoryStream(blob), stated), "compressed");
        var noZstd = Measure(() => ProofExportZstd.Check(new MemoryStream(bytes), stated), "no zstd");

        ProofExportRuns.Refused(plain, ProofExportCodes.META_INVALID, 1);
        ProofExportRuns.Refused(compressed, ProofExportCodes.META_INVALID, 1);
        ProofExportRuns.Refused(noZstd, ProofExportCodes.COMPRESSION_INVALID, 0);
    }

    [Test]
    public void AnExportOfItsMetaLineAloneAllocatesNoTableTest()
    {
        // Accepted, and nothing in it the rule could compare: no entry, no table.
        var bytes = new ProofExportBuilder().ToBytes();
        var stated = new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = ProofExportBuilder.GITHASH, Bytes = 64 * MEBIBYTE };
        ProofExportPrecheck.Check(new MemoryStream(bytes), stated);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), stated);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Lines, Is.EqualTo(1));
            Assert.That(verdict.DuplicatesChecked, Is.True, "the rule ran over all there was");
            Assert.That(allocated, Is.LessThan(FIXED_BYTES));
        });
    }

    [Test]
    public void ARunWithoutTheTableAllocatesTwoBytesAnEntryAndTheNamesTest()
    {
        var export = Large(200_000);
        var bytes = export.ToBytes();
        var limits = new ProofExportLimits { MaxDuplicateEntries = 1 };
        var lists = 2 * (export.NextExpression + export.NextName) + 2 * BLOCK_BYTES + Names(export);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes, "chain.end"), limits);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        TestContext.Out.WriteLine($"{bytes.Length} bytes, {verdict.Lines} lines: {allocated} bytes allocated; the lists {lists}, fixed {FIXED_BYTES}");
        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.DuplicatesChecked, Is.False);
            Assert.That(allocated, Is.LessThan(lists + FIXED_BYTES));
        });
    }

    [Test]
    public void TheTableIsSizedFromTheStatedSizeAloneTest()
    {
        const long megabyte = 1_000_000;
        Assert.Multiple(() =>
        {
            // A small export: three slots for four bytes, which nothing can fill.
            Assert.That(ProofExportTable.SlotsFor(4_000, ProofExportLimits.DUPLICATE_ENTRIES), Is.EqualTo(3_016));
            // A kit of 472.5 MB: 18.1 million slots, 145 MB.
            Assert.That(ProofExportTable.SlotsFor(472_539_390, ProofExportLimits.DUPLICATE_ENTRIES) * ProofExportTable.SLOT_BYTES / megabyte, Is.EqualTo(144));
            // The largest export measured, 5.17 GB: 156 million slots, 1.25 GB.
            Assert.That(ProofExportTable.SlotsFor(5_172_274_528, ProofExportLimits.DUPLICATE_ENTRIES) * ProofExportTable.SLOT_BYTES / megabyte, Is.EqualTo(1_250));
            // Never more than three slots for two of the entries the rule covers: 1.536 GB.
            Assert.That(ProofExportTable.SlotsFor(ProofExportLimits.EXPORT_BYTES, ProofExportLimits.DUPLICATE_ENTRIES), Is.EqualTo(192_000_000));
            Assert.That(ProofExportTable.SlotsFor(long.MaxValue, ProofExportLimits.DUPLICATE_ENTRIES), Is.EqualTo(192_000_000));
            // No stated size: the base table, 32 MiB.
            Assert.That(ProofExportTable.SlotsFor(0, ProofExportLimits.DUPLICATE_ENTRIES), Is.EqualTo(1 << 22));
            Assert.That(ProofExportTable.SlotsFor(-1, ProofExportLimits.DUPLICATE_ENTRIES), Is.EqualTo(1 << 22));
            // A lowered limit lowers the table with it.
            Assert.That(ProofExportTable.SlotsFor(5_172_274_528, 1_000), Is.EqualTo(1_500));
            Assert.That(ProofExportTable.SlotsFor(0, 1), Is.EqualTo(16));
        });
    }

    #endregion

    #region Speed Tests

    [Test]
    public void AMillionLinesAreReadInSecondsTest()
    {
        // Not a measurement (the real exports have a job of their own): a guard against a reader
        // that has become slow by an order of magnitude.
        var bytes = Large(1_000_000).ToBytes();
        var watch = Stopwatch.StartNew();

        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes, "chain.end"));

        watch.Stop();
        TestContext.Out.WriteLine($"{bytes.Length} bytes, {verdict.Lines} lines in {watch.ElapsedMilliseconds} ms: {bytes.Length / 1e6 / watch.Elapsed.TotalSeconds:F0} MB/s");
        ProofExportRuns.Accepted(verdict);
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)));
    }

    #endregion

    #region Tools

    /// <summary>Runs a check, and holds what the run allocated to the fixed amount: no table.</summary>
    private static ProofExportCheckData Measure(Func<ProofExportCheckData> check, string label)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var verdict = check();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        TestContext.Out.WriteLine($"{label}: {verdict.Verdict}, {allocated} bytes allocated");
        Assert.That(allocated, Is.LessThan(FIXED_BYTES), label);
        return verdict;
    }

    /// <summary>An export of so many applications (a tree two wide, so no term is deep) and names, with one theorem at its end.</summary>
    /// <summary>What a run keeps of an export's names for the axioms used, at most.</summary>
    private static long Names(ProofExportBuilder export)
    {
        return (NAME_BYTES + NAME_TEXT_BYTES) * export.NextName + NAME_BLOCKS_BYTES;
    }

    private static ProofExportBuilder Large(int expressions, int names = 0)
    {
        var export = new ProofExportBuilder();
        var root = export.Name("chain");
        export.Sort(0);
        export.Bvar(0);
        for (var index = 0; index < expressions; index++)
            export.Lines.Add($"{{\"app\":{{\"arg\":{(index + 3) / 2},\"fn\":{(index + 2) / 2}}},\"ie\":{index + 2}}}");
        export.NextExpression += expressions;
        for (var index = 0; index < names; index++)
            export.Lines.Add($"{{\"in\":{index + 2},\"str\":{{\"pre\":{(index % 7 == 0 ? root : index + 1)},\"str\":\"part{index}\"}}}}");
        export.NextName += names;
        export.Theorem(export.Name("chain.end"), 0, export.NextExpression - 1);
        return export;
    }

    #endregion
}
