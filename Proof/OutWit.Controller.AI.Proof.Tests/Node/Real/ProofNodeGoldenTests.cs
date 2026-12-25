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
/// every process; and the machine's benchmark judges its fixed set as it must, and gives rates that say what packages
/// of the golden items take. How long each took is written.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofNodeReal.GOLDEN)]
[NonParallelizable]
public sealed class ProofNodeGoldenTests
{
    #region Constants

    private const long BUDGET = ProofLeanGolden.BUDGET;

    /// <summary>The entries of each of the two packages the rates are held to: as a run cuts them.</summary>
    private const int PACKAGE = 8;

    /// <summary>
    /// How far a rate may be from what the golden packages take, either way. They are other items than the benchmark's, with
    /// exports of other sizes, on a hosted machine: the golden ones take twice as long to check, on Linux as on Windows,
    /// since some of them compute for longer, and as long to export and to confirm.
    /// </summary>
    private const double OFF = 3;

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

    /// <summary>The seconds of a confirmation in the package of them.</summary>
    private double m_confirmations;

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
        var watch = Stopwatch.StartNew();
        m_confirmed = await RunAsync<ProofConfirmEntryData, ProofConfirmRowData>("Proof.ConfirmBatch", ProofPackageKind.Confirmations, ProofPackageKind.ConfirmationRows, ProofResultWords.CONFIRM,
            confirmations, entry => entry.Index);
        m_confirmations = watch.Elapsed.TotalSeconds / confirmations.Count;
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
        var done = await m_engine.CancelAsync(SOON);
        var ended = await Task.WhenAny(job, Task.Delay(SOON));
        TestContext.Out.WriteLine($"{string.Join(' ', running)} ran; the job and its node ended {watch.Elapsed.TotalSeconds:F1} s after the cancel");

        Assert.Multiple(() =>
        {
            Assert.That(running, Is.Not.Empty);
            Assert.That(done, Is.True, "the package ended soon after the cancel");
            Assert.That(ended, Is.SameAs(job), "and the job with it");
            Assert.That(ProofNodeReal.Running(m_engine), Is.Empty, "no process of the node is left");
            Assert.That(m_engine.Temp.Left, Is.Empty);
            Assert.That(m_engine.Nodes.Ended.Last(), Is.EqualTo(WitProcessingResult.Cancelled));
        });
    }

    #endregion

    #region Benchmark Tests

    /// <summary>
    /// The machine judges the fixed sets as it must, and each rate is held to what the machine takes for an entry of
    /// golden packages of the same work: of checks, half of them accepted and none that runs into its cap; of challenges;
    /// and of the confirmations above.
    /// </summary>
    [Test]
    public async Task TheMachineJudgesTheBenchmarksSetAsItMustTest()
    {
        var rows = m_rows.Where(row => row.Row.Execution == ProofResultWords.COMPLETED).ToList();
        var accepted = rows.Where(row => row.Row.Verdict == ProofResultWords.ACCEPTED).Take(PACKAGE).Select(row => row.Row.Index);
        var others = rows.Where(row => row.Row.Verdict != ProofResultWords.ACCEPTED).Take(PACKAGE).Select(row => row.Row.Index);
        var items = accepted.Zip(others, (one, other) => new[] { m_items[one], m_items[other] }).SelectMany(pair => pair).ToList();
        var challenges = ProofNodeChain.Challenges(m_items).Take(2 * PACKAGE).ToList();

        var check = await RateAsync("Proof.CheckBatch", () => ShareAsync("Proof.CheckBatch", ProofPackageKind.Items, ProofResultWords.RECHECK, items, item => item.Index));
        var challenge = await RateAsync("Proof.ChallengeExport", () => ShareAsync("Proof.ChallengeExport", ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, challenges, entry => entry.Index));
        var confirm = await RateAsync("Proof.ConfirmBatch", () => Task.FromResult(m_confirmations));

        Assert.That(new[] { check, challenge, confirm }, Is.All.InRange(1 / OFF, OFF), "the seconds an entry by the rate, over those of the packages");
    }

    #endregion

    #region Tools

    /// <summary>Measures the node at an activity, and says the seconds an entry by its rate over those of packages.</summary>
    private async Task<double> RateAsync(string activity, Func<Task<double>> packages)
    {
        var watch = Stopwatch.StartNew();
        var lines = m_engine.Log.Lines.Count;
        var result = (WitBenchmarkResult)await m_engine.Node.RunBenchmark(activity);
        TestContext.Out.WriteLine($"{activity}: {ProofBenchmark.Describe(result)}; {watch.Elapsed.TotalSeconds:F0} s in all");
        foreach (var line in m_engine.Log.Lines.Skip(lines).Select(line => line.Text).Where(line => line.StartsWith("Proof: ", StringComparison.Ordinal)))
            TestContext.Out.WriteLine("    " + line);

        Assert.That(result.Iterations, Is.Positive, m_engine.Log.Text);
        var each = await packages();
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{activity}: {1 / result.Rate:F2} s an entry by the benchmark, {each:F2} s in golden packages: {1 / result.Rate / each:F2}"));
        return 1 / result.Rate / each;
    }

    /// <summary>The seconds an entry takes in two packages the node is given at once.</summary>
    private async Task<double> ShareAsync<T>(string activity, ProofPackageKind kind, string verification, IReadOnlyList<T> entries, Func<T, int> index) where T : class
    {
        var packages = new List<ProofBatchData>();
        foreach (var part in entries.Chunk(PACKAGE))
            packages.Add(await PackageAsync(kind, verification, part, index));

        var watch = Stopwatch.StartNew();
        var answers = await Task.WhenAll(packages.Select(package => m_engine.HandAsync(activity, package)));
        Assert.That(answers.Select(answer => answer.FaultCode), Is.All.Empty);
        return watch.Elapsed.TotalSeconds / entries.Count;
    }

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
