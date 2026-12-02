using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The golden set through Lean: the 646 items of the <c>check</c> mode, each sanitized and
/// assembled by the language layer and run by the controller's own code (a fresh Lean process of
/// the profile writing the text's compiled module, the controller's module built for the
/// toolchain, the verdict read from what Lean said), held to the verdict the committed list
/// states, every one of them by its verdict: the challenge elaborates under the profile's budget
/// and the solution under the item's, so an item made with a low budget is held to
/// <c>budget</c>. The ten items made with an added axiom are refused by the layer and never reach
/// Lean. A difference fails the test, except a flip: an item whose solution ends within a hair of
/// its budget may land on either side of it, which is reported and not counted. Every accepted
/// item is exported by the toolchain's exporter from its module, and the export must pass the
/// pre-check; no message kept of any item holds an absolute path, a folder of the machine or the
/// user's name. The counts by verdict and by execution, the time, the class of the first errors
/// and what the exports cost are printed, and a row of every item, with its export's digest, is
/// written for the comparison of the paths and the platforms. Runs on the build server only,
/// where <c>Lean/Real/get.sh</c> put the profile.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
[Category(FRESH)]
[NonParallelizable]
public sealed class ProofLeanGoldenTests
{
    #region Constants

    /// <summary>The category of the tests that run Lean.</summary>
    public const string CATEGORY = "Lean";

    /// <summary>The tests of the fresh path, with the exports of its accepted items: a job of their own on each platform.</summary>
    public const string FRESH = "LeanFresh";

    /// <summary>The tests of the pool, with the exports of its accepted items: a job of their own on each platform.</summary>
    public const string POOL = "LeanPool";

    /// <summary>The exports of the challenges of the golden set, one for each key: a job of their own on each platform.</summary>
    public const string CHALLENGES = "LeanChallenges";

    /// <summary>The measurement of pooled processes' memory: the first step of the pool's job, before any other Lean work on the machine.</summary>
    public const string MEMORY = "LeanMemory";

    private const int ITEMS = 646;

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;
    private ProofLeanPreludeBuild m_build = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var profile = ProofLeanData.RequireProfile();
        m_setup = ProofLeanData.WithPrelude(profile, out var build);
        m_build = build;
        TestContext.Progress.WriteLine($"the controller's module: built {build.Built} in {build.Seconds:F1} s, SHA-256 {build.Sha256}");
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
    }

    #endregion

    #region Golden Tests

    [Test]
    public void EveryGoldenItemHasTheVerdictOfTheListTest()
    {
        var listed = ProofLeanGolden.Listed();
        var run = ProofLeanGolden.Fresh(m_setup);

        var differences = new List<string>();
        var flips = new List<string>();
        var refused = new List<string>();
        foreach (var item in run.Items.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!run.Results.TryGetValue(item.Id, out var result))
            {
                refused.Add(item.Id);
                if (item.Row["rule"] != ProofLeanGolden.MADE_AXIOM)
                    differences.Add($"{item.Id}: refused by the layer ({item.Refusal}), expected {item.Expected}");
                continue;
            }

            var got = ProofLeanGolden.Word(result);
            if (got == item.Expected)
                continue;

            if (ProofLeanGolden.IsFlip(item.Expected, got, result, item.Row))
                flips.Add($"{item.Id}: {got} (the list: {item.Expected}), {result.SolutionHeartbeats} heartbeats against a budget of {ProofLeanGolden.Budget(item.Row)} thousand");
            else
                differences.Add($"{item.Id}: {got} ({ProofCheckWords.Of(result.Execution)}, {result.Cause}), expected {item.Expected}; first error: {Shown(result.FirstError)}");
        }

        TestContext.Out.WriteLine($"the controller's module: built in {m_build.Seconds:F1} s, {new FileInfo(m_build.Compiled).Length} bytes, SHA-256 {m_build.Sha256}");
        TestContext.Out.WriteLine($"the part of the set: {ProofLeanData.Shard().Part} of {ProofLeanData.Shard().Parts}");
        Print(run.Results.Values.ToList(), run.Seconds, run.Items.Count);
        TestContext.Out.WriteLine($"refused by the layer: {refused.Count} ({string.Join(", ", refused)})");
        TestContext.Out.WriteLine($"flips: {flips.Count}");
        flips.ForEach(flip => TestContext.Out.WriteLine("  " + flip));
        TestContext.Out.WriteLine($"differences: {differences.Count}");
        differences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));
        WriteRows(run);

        Assert.Multiple(() =>
        {
            var (part, parts) = ProofLeanData.Shard();
            if (ProofLeanData.Limit() == 0)
            {
                Assert.That(listed, Has.Count.EqualTo(ITEMS), "the list holds every item");
                Assert.That(run.Items, Has.Count.EqualTo(Enumerable.Range(0, ITEMS).Count(index => index % parts == part - 1)), "every item of the list (of this part of it) was run");
            }

            Assert.That(refused, Is.EquivalentTo(run.Items.Where(item => item.Row["rule"] == ProofLeanGolden.MADE_AXIOM).Select(item => item.Id)), "the layer refuses the items made with an added axiom, and no other");
            Assert.That(differences, Is.Empty, "every item has the verdict of the list, flips aside");
        });
    }

    [Test]
    public void EveryAcceptedItemIsExportedAndPassesThePrecheckTest()
    {
        var run = ProofLeanGolden.Fresh(m_setup);
        var accepted = run.Results.Where(pair => pair.Value.Verdict == ProofCheckVerdict.Accepted).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToList();
        var failed = accepted.Where(id => !run.Exports.TryGetValue(id, out var export) || !export.IsExported)
            .Select(id => $"{id}: {(run.Exports.TryGetValue(id, out var export) ? $"{export.Outcome}: {export.Reason}" : "no export")}").ToList();
        var exports = run.Exports.Values.ToList();
        var processes = run.Results.Values.Where(result => result.Verdict == ProofCheckVerdict.Accepted).Select(result => result.Seconds).Order().ToList();

        TestContext.Out.WriteLine($"the fresh path: {accepted.Count} items accepted, {exports.Count(export => export.IsExported)} exported; {ProofLeanGoldenExports.Describe(exports)}");
        if (processes.Count > 0)
            TestContext.Out.WriteLine($"the fresh process of an accepted item, which wrote its module, seconds: median {processes[processes.Count / 2]:F1}, most {processes[^1]:F1}");

        failed.ForEach(failure => TestContext.Out.WriteLine("  " + failure));

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.Not.Empty);
            Assert.That(failed, Is.Empty, "every accepted item is exported, and the pre-check accepts its export");
            Assert.That(exports.Where(export => export.IsExported).Select(export => export.Sha256), Is.All.Match("^[0-9a-f]{64}$"));
        });
    }

    [Test]
    public void NoKeptMessageNamesTheMachineTest()
    {
        var run = ProofLeanGolden.Fresh(m_setup);
        var messages = run.Results.Select(pair => (pair.Key + " (first error)", pair.Value.FirstError))
            .Concat(run.Exports.Select(pair => (pair.Key + " (export)", pair.Value.Reason)));

        var leaks = ProofLeanGoldenExports.Leaks(messages, [m_setup.Root, m_setup.Profile, ProofLeanData.Work(), .. m_setup.SearchPath]);
        TestContext.Out.WriteLine($"messages kept: {run.Results.Values.Count(result => result.FirstError.Length > 0)} first errors, "
            + $"{run.Exports.Values.Count(export => export.Reason.Length > 0)} reasons of exports; naming the machine: {leaks.Count}");
        leaks.ForEach(leak => TestContext.Out.WriteLine("  " + leak));

        Assert.That(leaks, Is.Empty);
    }

    #endregion

    #region Tools

    private static void Print(List<ProofCheckResult> results, double seconds, int count)
    {
        TestContext.Out.WriteLine($"{count} items in {seconds:F0} s, {ProofLeanData.Degree()} at a time: {60.0 * count / Math.Max(1, seconds):F1} items a minute");
        TestContext.Out.WriteLine("by verdict: " + ProofLeanGolden.Counts(results.Select(result => ProofCheckWords.Of(result.Verdict))));
        TestContext.Out.WriteLine("by execution: " + ProofLeanGolden.Counts(results.Select(result => ProofCheckWords.Of(result.Execution))));
        TestContext.Out.WriteLine("by cause: " + ProofLeanGolden.Counts(results.Where(result => result.Cause != ProofCheckCause.None).Select(result => result.Cause.ToString())));
        TestContext.Out.WriteLine("refused axioms by class: " + ProofLeanGolden.Counts(results.Where(result => result.Verdict == ProofCheckVerdict.AxiomsRefused).Select(result => ProofCheckWords.Of(result.AxiomClass))));
        TestContext.Out.WriteLine("first errors by class (rejected): " + ProofLeanGolden.Counts(results.Where(result => result.Verdict == ProofCheckVerdict.Rejected).Select(result => ProofCheckWords.Of(result.ErrorKind))));
        TestContext.Out.WriteLine("first errors by class (challenge_error): " + ProofLeanGolden.Counts(results.Where(result => result.Verdict == ProofCheckVerdict.ChallengeError).Select(result => ProofCheckWords.Of(result.ErrorKind))));
        TestContext.Out.WriteLine("the openings of the first errors of the class other: " + ProofLeanGolden.Counts(results.Where(result => result.ErrorKind == ProofCheckErrorKind.Other).Select(result => Opening(result.FirstError))));

        var times = results.Select(result => result.Seconds).Order().ToList();
        var peaks = results.Select(result => result.PeakMemory).Order().ToList();
        if (times.Count > 0)
        {
            TestContext.Out.WriteLine($"seconds a process: median {times[times.Count / 2]:F1}, 90th percentile {times[times.Count * 9 / 10]:F1}, most {times[^1]:F1}");
            TestContext.Out.WriteLine($"peak memory a process tree, MiB: median {peaks[peaks.Count / 2] >> 20}, most {peaks[^1] >> 20}");
        }

        var lean = results.Select(result => result.Lean).Where(version => version.Length > 0).Distinct().ToList();
        TestContext.Out.WriteLine("Lean as the reports state it: " + string.Join(", ", lean));
    }

    private static void WriteRows(ProofLeanGoldenRun run)
    {
        if (Environment.GetEnvironmentVariable(ProofLeanData.ROWS_VARIABLE) is not { Length: > 0 } path)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        foreach (var item in run.Items.OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            var result = run.Results.GetValueOrDefault(item.Id);
            var row = new Dictionary<string, object?>
            {
                ["id"] = item.Id,
                ["expected"] = item.Expected,
                ["refusal"] = item.Refusal,
                ["path"] = "fresh",
                ["verdict"] = result == null ? null : ProofCheckWords.Of(result.Verdict),
                ["execution"] = result == null ? null : ProofCheckWords.Of(result.Execution),
                ["cause"] = result?.Cause.ToString(),
                ["axiom_class"] = result == null ? null : ProofCheckWords.Of(result.AxiomClass),
                ["error_kind"] = result == null ? null : ProofCheckWords.Of(result.ErrorKind),
                ["heartbeats"] = result?.SolutionHeartbeats,
                ["challenge_heartbeats"] = result?.ChallengeHeartbeats,
                ["value_hash"] = result?.ValueHash?.ToString(),
                ["seconds"] = result == null ? null : Math.Round(result.Seconds, 3),
                ["peak_memory"] = result?.PeakMemory
            };
            ProofLeanGoldenExports.Fields(run.Exports.GetValueOrDefault(item.Id), row);
            writer.Write(JsonSerializer.Serialize(row));
            writer.Write('\n');
        }
    }

    private static string Opening(string message)
    {
        var line = message.Split('\n')[0];
        return line.Length > 48 ? line[..48] : line;
    }

    private static string Shown(string message)
    {
        var text = message.ReplaceLineEndings(" ");
        return text.Length > 200 ? text[..200] : text;
    }

    #endregion
}
