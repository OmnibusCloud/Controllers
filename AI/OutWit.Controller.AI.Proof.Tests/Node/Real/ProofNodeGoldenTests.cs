using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Node.Real;

/// <summary>
/// The golden package through the engine's node on the real profile: forty items go out as one blob
/// and come back with the verdicts of the committed list and the exports the golden jobs made; their
/// challenges' exports are the golden jobs' too; every accepted item is confirmed; a cancel in the middle ends
/// every process; and the machine's benchmark judges its fixed set as it must. How long each took is written.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofNodeReal.GOLDEN)]
[NonParallelizable]
public sealed class ProofNodeGoldenTests
{
    #region Constants

    private const long BUDGET = ProofLeanGolden.BUDGET;

    /// <summary>A cancelled job ends within this, its processes with it.</summary>
    private static readonly TimeSpan SOON = TimeSpan.FromSeconds(15);

    #endregion

    #region Fields

    private readonly List<string> m_times = [];
    private ProofEngineRig m_engine = null!;
    private List<ProofItemData> m_items = null!;
    private List<ProofCheckRowData> m_rows = null!;
    private List<ProofChallengeRowData> m_challenges = null!;
    private List<ProofConfirmRowData> m_confirmed = null!;
    private ProofPreparationData m_prepared = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        m_engine = ProofNodeReal.Require();
        m_items = ProofNodeGolden.Items();
        m_prepared = await m_engine.PrepareAsync(ProofProfilePins.ID);

        m_rows = await RunAsync<ProofItemData, ProofCheckRowData>("Proof.CheckBatch", ProofPackageKind.Items, ProofPackageKind.Rows, ProofResultWords.CHECK, m_items, item => item.Index);

        var challenges = ProofNodeChain.Challenges(m_items);
        m_challenges = await RunAsync<ProofChallengeEntryData, ProofChallengeRowData>("Proof.ChallengeExport", ProofPackageKind.Challenges, ProofPackageKind.ChallengeRows, ProofResultWords.CHALLENGE_EXPORT,
            challenges, entry => entry.Index);

        var confirmations = ProofNodeChain.Confirmations(m_items, m_rows, m_challenges);
        m_confirmed = await RunAsync<ProofConfirmEntryData, ProofConfirmRowData>("Proof.ConfirmBatch", ProofPackageKind.Confirmations, ProofPackageKind.ConfirmationRows, ProofResultWords.CONFIRM,
            confirmations, entry => entry.Index);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_engine?.Dispose();
    }

    #endregion

    #region Golden Tests

    [Test]
    public void TheVerdictsAreTheListsTest()
    {
        m_times.ForEach(TestContext.Out.WriteLine);
        var listed = ProofLeanGolden.Listed();
        var words = m_rows.Select(row => ProofNodeGolden.Word(row.Row)).ToList();
        TestContext.Out.WriteLine(ProofLeanGolden.Counts(words));

        Assert.Multiple(() =>
        {
            Assert.That(m_prepared.Prepared, Is.EqualTo(ProofPreparationData.PROFILE), m_prepared.FaultMessage);
            Assert.That(m_prepared.Steps, Is.Empty, "the workflow prepared the profile");
            Assert.That(m_rows.Select(row => row.Row.Id), Is.EqualTo(ProofNodeGolden.Exports().Select(row => row.Id)), "the package of the committed list");
            Assert.That(m_rows.Zip(words).Where(pair => pair.Second != listed[pair.First.Row.Id]["expect"]).Select(pair => $"{pair.First.Row.Id}: {pair.Second}, the list {listed[pair.First.Row.Id]["expect"]}; {pair.First.Row.Error?.Message}"), Is.Empty);
        });
    }

    [Test]
    public void TheExportsAreTheGoldenJobsTest()
    {
        var byKey = m_challenges.ToDictionary(row => row.Key, row => row.Export?.Sha256 ?? ProofNodeGolden.NONE);

        Assert.Multiple(() =>
        {
            foreach (var (item, row, listed) in m_items.Zip(m_rows, ProofNodeGolden.Exports()))
            {
                Assert.That(row.Export?.Sha256 ?? ProofNodeGolden.NONE, Is.EqualTo(listed.Item), listed.Id);

                // The golden jobs leave out an item the sanitizer refuses, its challenge with it.
                if (row.Row.Status != ProofRunWords.REFUSED)
                    Assert.That(byKey[ProofNodeChain.KeyOf(item)], Is.EqualTo(listed.Challenge), $"the challenge of {listed.Id}");
            }
        });
    }

    [Test]
    public void AnExportTravelsAsMuchSmallerAsThePreflightReckonsTest()
    {
        var items = m_rows.Select(row => row.Export).OfType<ProofExportBlobData>().ToList();
        var challenges = m_challenges.Select(row => row.Export).OfType<ProofExportBlobData>().ToList();
        TestContext.Out.WriteLine(Packed("accepted items' exports", items));
        TestContext.Out.WriteLine(Packed("challenges' exports", challenges));
        TestContext.Out.WriteLine(Packed("all exports", [.. items, .. challenges]));

        Assert.Multiple(() =>
        {
            foreach (var exports in new[] { items, challenges })
                Assert.That((double)exports.Sum(export => export.Bytes) / exports.Sum(export => export.BlobBytes), Is.EqualTo(ProofPlanTraffic.PACKED).Within(5).Percent);
        });
    }

    [Test]
    public void EveryAcceptedItemIsConfirmedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(m_confirmed, Has.Count.EqualTo(ProofNodeGolden.Exports().Count(row => row.Item != ProofNodeGolden.NONE)));
            Assert.That(m_confirmed.Where(row => row.Result != ProofRunWords.CONFIRMED).Select(row => $"{row.Index}: {row.Outcome}, {row.Execution}, {row.Refusal}: {row.Message}"), Is.Empty);
        });
    }

    [Test]
    public async Task NothingNamesTheMachineAndNothingIsLeftTest()
    {
        var diagnostics = await m_engine.DiagnosticsAsync();
        TestContext.Out.WriteLine(diagnostics);

        Assert.Multiple(() =>
        {
            Assert.That(diagnostics.ProfilesHeld, Is.EqualTo(new[] { ProofProfilePins.ID }));
            Assert.That(diagnostics.CheckDegree, Is.Positive);
            Assert.That(m_engine.Temp.Left, Is.Empty);
            Assert.That(ProofNodeReal.Running(m_engine), Is.Empty);
        });
        m_engine.AssertNoLeak([diagnostics.ToString(), .. m_rows.Select(row => row.Row + row.Row.Error?.Message), .. m_challenges.Select(row => row + row.Message), .. m_confirmed.Select(row => row + row.Message)]);
    }

    #endregion

    #region Cancel Tests

    [Test]
    public async Task ACancelInTheMiddleEndsEveryProcessTest()
    {
        var package = await PackageAsync(ProofPackageKind.Items, ProofResultWords.CHECK, m_items, item => item.Index);
        var job = m_engine.StartAsync(package);
        var watch = Stopwatch.StartNew();
        while (ProofNodeReal.Running(m_engine).Count == 0 && watch.Elapsed < TimeSpan.FromMinutes(2) && !job.IsCompleted)
            await Task.Delay(200);

        // The first processes import the library, then items run.
        await Task.Delay(TimeSpan.FromSeconds(20));
        var running = ProofNodeReal.Running(m_engine);

        watch.Restart();
        m_engine.Cancel();
        var ended = await Task.WhenAny(job, Task.Delay(SOON));
        TestContext.Out.WriteLine($"{string.Join(' ', running)} ran; the job ended {watch.Elapsed.TotalSeconds:F1} s after its cancel");

        Assert.Multiple(() =>
        {
            Assert.That(running, Is.Not.Empty);
            Assert.That(ended, Is.SameAs(job));
            Assert.That(ProofNodeReal.Running(m_engine), Is.Empty, "no process of the node is left");
            Assert.That(m_engine.Temp.Left, Is.Empty);
            Assert.That(m_engine.Nodes.Ended.Last(), Is.EqualTo(WitProcessingResult.Cancelled));
        });
    }

    #endregion

    #region Benchmark Tests

    [Test]
    public async Task TheMachineJudgesTheBenchmarksSetAsItMustTest()
    {
        var watch = Stopwatch.StartNew();
        var result = await m_engine.Node.RunBenchmark("Proof.CheckBatch");
        TestContext.Out.WriteLine($"{ProofBenchmark.Describe((WitBenchmarkResult)result)}; {watch.Elapsed.TotalSeconds:F0} s");

        Assert.Multiple(() =>
        {
            Assert.That(result.Iterations, Is.Positive, m_engine.Log.Text);
            Assert.That(result.Rate, Is.Positive);
        });
    }

    #endregion

    #region Tools

    private static string Packed(string what, IReadOnlyList<ProofExportBlobData> exports)
    {
        var (bytes, packed) = (exports.Sum(export => export.Bytes), exports.Sum(export => export.BlobBytes));
        return string.Create(CultureInfo.InvariantCulture, $"{exports.Count} {what}: {bytes} bytes, packed {packed}, {(double)bytes / packed:F2} times smaller; "
            + $"the median {Median(exports, export => export.Bytes)} bytes, packed {Median(exports, export => export.BlobBytes)}; the largest {exports.Max(export => export.Bytes)}, packed {exports.Max(export => export.BlobBytes)}");
    }

    private static long Median(IReadOnlyList<ProofExportBlobData> exports, Func<ProofExportBlobData, long> size)
    {
        var sizes = exports.Select(size).Order().ToList();
        return (sizes[(sizes.Count - 1) / 2] + sizes[sizes.Count / 2]) / 2;
    }

    private async Task<List<TRow>> RunAsync<TEntry, TRow>(string activity, ProofPackageKind kind, ProofPackageKind rows, string verification, IReadOnlyCollection<TEntry> entries, Func<TEntry, int> index)
        where TEntry : class where TRow : class
    {
        var package = await PackageAsync(kind, verification, entries, index);
        var blobs = m_engine.Blobs.Count;
        var lines = m_engine.Log.Lines.Count;
        var watch = Stopwatch.StartNew();
        var answer = await m_engine.HandAsync(activity, package);
        m_times.Add($"{activity}: {entries.Count} entries in {watch.Elapsed.TotalSeconds:F0} s at degree {answer.Degree}; the package {package.EntriesBytes >> 10} KiB, its rows {answer.SizeBytes >> 10} KiB and {m_engine.Blobs.Count - blobs - 1} exports; "
            + $"a process's peak {answer.PeakBytes >> 20} MiB; {answer.Kills} ended by a cap, {answer.Restarts} pooled ones started again {answer.FaultCode}");
        m_times.AddRange(m_engine.Log.Lines.Skip(lines).Select(line => line.Text).Where(line => line.StartsWith("Proof: ", StringComparison.Ordinal)).Select(line => "    " + line));
        m_times.ForEach(TestContext.Progress.WriteLine);
        return ProofNodeRig.Rows<TRow>(m_engine.Blobs, answer, rows);
    }

    private async Task<ProofBatchData> PackageAsync<T>(ProofPackageKind kind, string verification, IReadOnlyCollection<T> entries, Func<T, int> index) where T : class
    {
        var package = await ProofNodeRig.PackageAsync(m_engine.Blobs, m_engine.Root, kind, verification, entries, index);
        package.Options!.MaxHeartbeats = BUDGET;
        package.Options.HardCapSeconds = (int)ProofLeanData.DEFAULT_HARD_CAP.TotalSeconds;
        return package;
    }

    #endregion
}
