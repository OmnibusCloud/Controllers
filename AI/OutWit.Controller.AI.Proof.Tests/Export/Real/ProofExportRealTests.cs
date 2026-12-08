using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export.Real;

/// <summary>
/// Real exports, read from their zstd form in one pass as a node would read them: two completed
/// formalizations of about half a gigabyte (PFR, Carleson) and one of five (the shorter RH/GRH
/// proof, as its verification report publishes it). Each is accepted, with the digests of its
/// pins and the counts measured when the pre-check was first tried on it; the large one within a
/// bound of time and of memory. The exports are not in the repository: the job "exports" of the
/// workflow gets them, and here a missing one is a failure on the build server and a skip elsewhere.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
[NonParallelizable]
public sealed class ProofExportRealTests
{
    #region Constants

    /// <summary>The category of the tests that need the exports.</summary>
    public const string CATEGORY = "Exports";

    private const long MEGABYTE = 1_000_000;
    private const long GIBIBYTE = 1024L * 1024 * 1024;

    /// <summary>What a run allocates whatever the export's size: its line buffer and its small objects.</summary>
    private const long FIXED_BYTES = 4 * 1024 * 1024;

    /// <summary>The lists of a run grow a block of 64 KiB at a time.</summary>
    private const long BLOCK_BYTES = 64 * 1024;

    /// <summary>What a run keeps of every name for the axioms used: where its prefix is and where its part's text starts, and room for the text.</summary>
    private const long NAME_BYTES = 12 + 16;

    /// <summary>The large export is read in under a minute on a hosted runner of four cores (49 s when first measured); this is the bound a slow one is held to.</summary>
    private static readonly TimeSpan LARGE_TIME = TimeSpan.FromMinutes(3);

    /// <summary>The most memory the test process holds while it reads the large export: the table (1.25 GB), two bytes an expression (0.19 GB), the decoder, the runtime.</summary>
    private const long LARGE_WORKING_SET = 2 * GIBIBYTE;

    private static readonly ProofExportCheckData PFR = new()
    {
        Lines = 8_787_577, Names = 392_061, Levels = 3_041, Expressions = 8_332_248, Constants = 62_656, Theorems = 46_923, LongestLine = 1_810, DeepestTerm = 354
    };

    private static readonly ProofExportCheckData CARLESON = new()
    {
        Lines = 9_055_722, Names = 391_222, Levels = 2_857, Expressions = 8_600_201, Constants = 63_585, Theorems = 48_980, LongestLine = 1_810, DeepestTerm = 362
    };

    private static readonly ProofExportCheckData GRH = new()
    {
        Lines = 94_888_225, Names = 1_356_767, Levels = 13_275, Expressions = 93_313_601, Constants = 209_643, Theorems = 165_589, LongestLine = 5_009, DeepestTerm = 1_572,
        LargestLiteralDigits = 1_366
    };

    #endregion

    #region Export Tests

    [Test]
    public void TheExportOfPfrIsAcceptedWithItsCountsTest()
    {
        var verdict = Read("PFR", out _, out _, out _);

        Hold(verdict, "PFR", PFR, literal: false);
    }

    [Test]
    public void TheExportOfCarlesonIsAcceptedWithItsCountsTest()
    {
        var verdict = Read("CARLESON", out _, out _, out _);

        Hold(verdict, "CARLESON", CARLESON, literal: false);
    }

    [Test]
    public void TheLargeExportIsAcceptedInBoundedTimeAndMemoryTest()
    {
        var path = ProofExportData.Require("GRH");
        var pins = ProofExportData.Pins();

        var verdict = Read("GRH", out var elapsed, out var allocated, out var entries);

        using var process = Process.GetCurrentProcess();
        var table = entries.Slots * ProofExportTable.SLOT_BYTES;
        var lists = 2 * (verdict.Expressions + verdict.Names) + 2 * BLOCK_BYTES;
        var names = NAME_BYTES * verdict.Names + 6 * BLOCK_BYTES;
        TestContext.Out.WriteLine($"memory: {allocated / MEGABYTE} MB allocated by the run (the table {table / MEGABYTE} MB, the lists {lists / MEGABYTE} MB, the names at most {names / MEGABYTE} MB); "
                                  + $"the process's peak working set {process.PeakWorkingSet64 / MEGABYTE} MB");

        Hold(verdict, "GRH", GRH, literal: true);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.BlobSha256, Is.EqualTo(pins["GRH_BLOB_SHA256"]), "the compressed file is the published one");
            Assert.That(verdict.BlobBytes, Is.EqualTo(new FileInfo(path).Length).And.EqualTo(long.Parse(pins["GRH_BLOB_BYTES"])));
            Assert.That(elapsed, Is.LessThan(LARGE_TIME));
            Assert.That(allocated, Is.LessThan(table + lists + names + FIXED_BYTES), "the run allocates its table, two bytes an expression and a name, the names for the axioms used, and a fixed amount");
            Assert.That(process.PeakWorkingSet64, Is.LessThan(LARGE_WORKING_SET));
        });
    }

    #endregion

    #region Tools

    /// <summary>Reads an export from its compressed file, in one pass, and prints what the run cost.</summary>
    internal static ProofExportCheckData Read(string key, out TimeSpan elapsed, out long allocated, out ProofExportEntries entries)
    {
        var path = ProofExportData.Require(key);
        var size = new FileInfo(path).Length;
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);

        // What earlier tests left is let go first, so that the memory measured is this run's.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        long progress = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        var verdict = ProofExportZstd.Check(file, ProofExportData.Expect(key, size), ProofExportLimits.Default, read => progress = read, CancellationToken.None, null, out entries);
        watch.Stop();
        allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        elapsed = watch.Elapsed;

        TestContext.Out.WriteLine($"{key}: {verdict.Verdict}{(verdict.IsAccepted ? "" : $" at line {verdict.Line}: {verdict.Reason}")}");
        TestContext.Out.WriteLine($"  {size} compressed bytes, {verdict.Bytes} bytes, {verdict.Lines} lines in {elapsed.TotalSeconds:F1} s: {verdict.Bytes / 1e6 / elapsed.TotalSeconds:F0} MB/s");
        TestContext.Out.WriteLine($"  names {verdict.Names}, levels {verdict.Levels}, expressions {verdict.Expressions}, constants {verdict.Constants}, theorems {verdict.Theorems}");
        TestContext.Out.WriteLine($"  longest line {verdict.LongestLine}, largest literal {verdict.LargestLiteralDigits} digits, deepest term {verdict.DeepestTerm}, repeated-entry rule ran: {verdict.DuplicatesChecked}");
        TestContext.Out.WriteLine($"  axioms used: {string.Join(", ", verdict.AxiomsUsed ?? [])}");
        TestContext.Out.WriteLine($"  the table: {entries.Keys} keys in {entries.Slots} slots ({100.0 * entries.Keys / entries.Slots:F1} % full, {(double)entries.Keys / Math.Max(1, verdict.Names + verdict.Levels + verdict.Expressions - 2):F3} keys an entry), {(double)entries.Probes / Math.Max(1, entries.Keys):F2} slots read a key");
        TestContext.Out.WriteLine($"  sha256 {verdict.Sha256}, compressed {verdict.BlobSha256}");
        TestContext.Out.WriteLine($"  processor: {Processor()}, {Environment.ProcessorCount} cores");
        Assert.That(progress, Is.EqualTo(size), "progress ends at the compressed size");
        return verdict;
    }

    /// <summary>Holds a verdict to its export's pins and counts.</summary>
    internal static void Hold(ProofExportCheckData verdict, string key, ProofExportCheckData expected, bool literal)
    {
        var pins = ProofExportData.Pins();
        ProofExportRuns.Hold(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED), $"line {verdict.Line}: {verdict.Reason}");
            Assert.That(verdict.Sha256, Is.EqualTo(pins[key + "_SHA256"]), "the export is the pinned one");
            Assert.That(verdict.Bytes, Is.EqualTo(long.Parse(pins[key + "_BYTES"])));
            Assert.That(verdict.DuplicatesChecked, Is.True, "the repeated-entry rule ran over the whole export");
            Assert.That(verdict.Lines, Is.EqualTo(expected.Lines));
            Assert.That(verdict.Names, Is.EqualTo(expected.Names));
            Assert.That(verdict.Levels, Is.EqualTo(expected.Levels));
            Assert.That(verdict.Expressions, Is.EqualTo(expected.Expressions));
            Assert.That(verdict.Constants, Is.EqualTo(expected.Constants));
            Assert.That(verdict.Theorems, Is.EqualTo(expected.Theorems));
            Assert.That(verdict.LongestLine, Is.EqualTo(expected.LongestLine));
            Assert.That(verdict.DeepestTerm, Is.EqualTo(expected.DeepestTerm));
            if (literal)
                Assert.That(verdict.LargestLiteralDigits, Is.EqualTo(expected.LargestLiteralDigits));
        });
    }

    /// <summary>The processor of the machine, as Linux names it: the times of two runs compare only on the same one.</summary>
    private static string Processor()
    {
        const string info = "/proc/cpuinfo";
        const string unnamed = "not named";
        if (!File.Exists(info))
            return unnamed;

        var model = File.ReadLines(info).FirstOrDefault(line => line.StartsWith("model name", StringComparison.Ordinal));
        return model?.Split(':', 2)[^1].Trim() ?? unnamed;
    }

    #endregion
}
