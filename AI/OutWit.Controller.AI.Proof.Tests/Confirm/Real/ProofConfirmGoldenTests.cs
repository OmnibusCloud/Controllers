using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// Every golden item the list holds to <c>accepted</c>, judged by the toolchain's comparator: the
/// item checked on the fresh path and exported, its challenge elaborated alone and exported under
/// the standard policy once for its key, and the item's export confirmed against the challenge's
/// export by this code (the inputs held to their records, the comparator under its caps, its ending
/// read by the pinned table). Every item the check accepts must be confirmed; an item that lands on
/// the other side of its budget is a flip, reported. The time and the peak memory of the
/// confirmations are printed, and a row of every item is written for the count across the parts.
/// Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(CONFIRM)]
[NonParallelizable]
public sealed class ProofConfirmGoldenTests
{
    #region Constants

    /// <summary>The confirmations of the golden set: a job of their own on each platform.</summary>
    public const string CONFIRM = "LeanConfirm";

    /// <summary>The drills of a confirmation: a step of the confirmations' job.</summary>
    public const string DRILLS = "LeanConfirmDrills";

    /// <summary>Where the golden confirmations write a row for each item.</summary>
    public const string ROWS_VARIABLE = "PROOF_LEAN_CONFIRM_ROWS";

    /// <summary>The memory cap of a confirmation's process tree: the least memory the plan asks of a confirming machine.</summary>
    public const long MEMORY_CAP = 4L << 30;

    /// <summary>What stands for the digest of the profile's manifest, as in the tests of the challenges.</summary>
    public static readonly string PROFILE = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("check profile: Lean 4.36.0, Mathlib v4.36.0")));

    #endregion

    #region Fields

    private ProofLeanSetup m_profile = null!;
    private ProofLeanSetup m_setup = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var profile = ProofLeanData.RequireProfile();
        m_profile = new ProofLeanSetup { Root = profile.Root, SearchPath = profile.SearchPath, Profile = profile.Profile, Tools = ProofConfirmTools.Require() };
        m_setup = ProofLeanData.WithPrelude(m_profile, out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
    }

    #endregion

    #region Golden Tests

    [Test]
    public void EveryAcceptedGoldenItemIsConfirmedTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "confirm");
        var items = ProofLeanGolden.Items(Path.Combine(folder, "items")).Where(item => item.Item != null && item.Expected == ProofCheckWords.ACCEPTED).ToList();
        var byKey = items.GroupBy(item => ProofChallengeExport.Key(PROFILE, item.Challenge!, item.Open), StringComparer.Ordinal).ToList();
        var rows = new ConcurrentDictionary<string, ProofConfirmGoldenRow>(StringComparer.Ordinal);

        var watch = Stopwatch.StartNew();
        var done = 0;
        Parallel.ForEach(byKey, new ParallelOptions { MaxDegreeOfParallelism = ProofLeanData.Degree() }, group =>
        {
            var challenge = Challenge(group.Key, group.First(), Path.Combine(folder, group.Key[..16]));
            foreach (var item in group)
                rows[item.Id] = Confirm(group.Key, item, challenge);

            ProofLeanGolden.Remove(Path.Combine(folder, group.Key[..16]));
            if (Interlocked.Increment(ref done) % 25 == 0)
                TestContext.Progress.WriteLine($"confirm: {done} of {byKey.Count} keys, {rows.Count} items, in {watch.Elapsed.TotalSeconds:F0} s");
        });
        var seconds = watch.Elapsed.TotalSeconds;

        var all = rows.Values.OrderBy(row => row.Id, StringComparer.Ordinal).ToList();
        var flips = all.Where(row => row.Verdict == ProofCheckWords.BUDGET).ToList();
        var failures = all.Where(row => row.Verdict != ProofCheckWords.BUDGET && row.Confirmation?.Result != ProofRunWords.CONFIRMED).ToList();
        Print(all, items.Count, byKey.Count, seconds, flips, failures);
        WriteRows(all);
        ProofLeanGolden.Remove(folder);

        Assert.Multiple(() =>
        {
            Assert.That(all, Has.Count.EqualTo(items.Count), "every item of this part was run");
            Assert.That(all.Count(row => row.Confirmation?.Result == ProofRunWords.CONFIRMED), Is.GreaterThan(0));
            Assert.That(failures.Select(row => row.Describe()), Is.Empty, "every item the check accepts is confirmed");
        });
    }

    #endregion

    #region Tools

    /// <summary>The challenge of a key, elaborated alone and exported under the standard policy.</summary>
    private ProofChallengeResult Challenge(string key, ProofLeanGoldenItem item, string folder)
    {
        return ProofChallengeExport.Run(m_profile, new ProofChallengeRequest
        {
            Key = key,
            Header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS },
            Challenge = item.Challenge!,
            Open = item.Open,
            Folder = folder
        });
    }

    /// <summary>One item checked on the fresh path, exported, and its export confirmed against its challenge's.</summary>
    private ProofConfirmGoldenRow Confirm(string key, ProofLeanGoldenItem item, ProofChallengeResult challenge)
    {
        try
        {
            var check = ProofLeanRun.Check(m_setup, item.Item!, module: true);
            if (check.Verdict != ProofCheckVerdict.Accepted)
                return new ProofConfirmGoldenRow { Id = item.Id, Verdict = ProofLeanGolden.Word(check) };

            var export = ProofCheckExports.Written(m_setup, item.Item!, check);
            if (!export.IsExported || challenge.Export?.IsExported != true)
                return new ProofConfirmGoldenRow { Id = item.Id, Verdict = ProofCheckWords.ACCEPTED, Export = export, Problem = $"export {export.Outcome}: {export.Reason}; challenge {challenge.Export?.Outcome.ToString() ?? ProofCheckWords.Of(challenge.Verdict)}" };

            var confirmation = ProofConfirmRun.Run(m_setup, new ProofConfirmRequest
            {
                Folder = Path.Combine(item.Item!.Folder, "confirm"),
                Theorem = item.Challenge!.Name,
                ChallengeKey = key,
                Solution = new ProofConfirmExport { Path = export.Path, Sha256 = export.Sha256, Bytes = export.Bytes },
                Challenge = new ProofConfirmExport { Path = challenge.Export.Path, Sha256 = challenge.Export.Sha256, Bytes = challenge.Export.Bytes },
                ChallengeExportKey = challenge.ExportKey,
                Lean = check.Lean.Length > 0 ? check.Lean : null,
                MemoryCap = MEMORY_CAP
            });

            return new ProofConfirmGoldenRow { Id = item.Id, Verdict = ProofCheckWords.ACCEPTED, Export = export, ChallengeExport = challenge.Export, Confirmation = confirmation };
        }
        finally
        {
            ProofLeanGolden.Remove(item.Item!.Folder);
        }
    }

    private static void Print(List<ProofConfirmGoldenRow> rows, int items, int keys, double seconds, List<ProofConfirmGoldenRow> flips, List<ProofConfirmGoldenRow> failures)
    {
        var confirmations = rows.Where(row => row.Confirmation is { Execution: ProofResultWords.COMPLETED }).Select(row => row.Confirmation!).ToList();
        TestContext.Out.WriteLine($"the part of the set: {ProofLeanData.Shard().Part} of {ProofLeanData.Shard().Parts}; {items} items the list holds to accepted, {keys} challenge keys");
        TestContext.Out.WriteLine($"checked, exported and confirmed in {seconds:F0} s, {ProofLeanData.Degree()} keys at a time");
        TestContext.Out.WriteLine("by the check's word: " + ProofLeanGolden.Counts(rows.Select(row => row.Verdict)));
        TestContext.Out.WriteLine("by confirmation: " + ProofLeanGolden.Counts(rows.Where(row => row.Confirmation != null).Select(row => row.Confirmation!.Result.Length > 0 ? row.Confirmation.Result : row.Confirmation.Execution)));
        TestContext.Out.WriteLine($"confirmed: {rows.Count(row => row.Confirmation?.Result == ProofRunWords.CONFIRMED)} of {rows.Count(row => row.Verdict == ProofCheckWords.ACCEPTED)} accepted");
        if (confirmations.Count > 0)
        {
            var times = confirmations.Select(confirmation => confirmation.Seconds).Order().ToList();
            var peaks = confirmations.Select(confirmation => confirmation.PeakMemory).Order().ToList();
            TestContext.Out.WriteLine($"a confirmation, seconds: median {times[times.Count / 2]:F1}, 90th percentile {times[times.Count * 9 / 10]:F1}, most {times[^1]:F1}");
            TestContext.Out.WriteLine($"a confirmation's peak memory, MiB: median {peaks[peaks.Count / 2] >> 20}, 90th percentile {peaks[peaks.Count * 9 / 10] >> 20}, most {peaks[^1] >> 20}");
        }

        TestContext.Out.WriteLine($"flips (budget): {flips.Count}");
        flips.ForEach(flip => TestContext.Out.WriteLine("  " + flip.Id));
        TestContext.Out.WriteLine($"not confirmed: {failures.Count}");
        failures.ForEach(failure => TestContext.Out.WriteLine("  " + failure.Describe()));
    }

    private static void WriteRows(List<ProofConfirmGoldenRow> rows)
    {
        if (Environment.GetEnvironmentVariable(ROWS_VARIABLE) is not { Length: > 0 } path)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        foreach (var row in rows)
        {
            writer.Write(JsonSerializer.Serialize(row.Fields()));
            writer.Write('\n');
        }
    }

    #endregion
}
