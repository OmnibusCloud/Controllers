using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node.Real;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The challenges of the golden set, each key once: the items the language layer takes grouped
/// by their challenge's key, every challenge elaborated alone under the profile's budget and
/// exported by the toolchain's exporter, the export held to the pre-check. A challenge of an item
/// the list holds to <c>challenge_error</c> does not elaborate alone either; every other challenge
/// does and is exported. How many keys the set has against how many texts, what the exports cost,
/// and a row for every key with its export's digest are written, for the comparison of the
/// platforms. No kept message names the machine. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.CHALLENGES)]
[NonParallelizable]
public sealed class ProofChallengeGoldenTests
{
    #region Constants

    /// <summary>The digest of the profile's manifest: the profile's identity, which the keys are made with.</summary>
    private const string PROFILE = ProofProfilePins.MANIFEST_SHA256;

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_setup = ProofLeanData.RequireProfile();
    }

    #endregion

    #region Golden Tests

    [Test]
    public void EveryChallengeKeyIsExportedOnceTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "challenges");
        var items = ProofLeanGolden.Items(Path.Combine(folder, "items")).Where(item => item.Challenge != null).ToList();
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS };
        var keyed = items.Select(item => (Item: item, Key: ProofChallengeExport.Key(PROFILE, item.Challenge!, item.Open))).ToList();
        var requests = keyed.Select(entry => new ProofChallengeRequest
        {
            Key = entry.Key,
            Header = header,
            Challenge = entry.Item.Challenge!,
            Open = entry.Item.Open,
            Folder = Path.Combine(folder, entry.Key[..16])
        }).ToList();
        var byKey = keyed.GroupBy(entry => entry.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Select(entry => entry.Item).ToList(), StringComparer.Ordinal);

        var watch = Stopwatch.StartNew();
        // One policy (the standard one): one export a challenge key, so the results are read by that key.
        var results = ProofChallengeExport.Set(m_setup, requests, ProofLeanData.Degree()).Values.ToDictionary(result => result.Key, StringComparer.Ordinal);
        var seconds = watch.Elapsed.TotalSeconds;

        var differences = new List<string>();
        foreach (var (key, members) in byKey.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var result = results[key];
            var erring = members.All(item => item.Expected == ProofCheckWords.CHALLENGE_ERROR);
            var mixed = !erring && members.Any(item => item.Expected == ProofCheckWords.CHALLENGE_ERROR);
            var ids = string.Join(", ", members.Select(item => item.Id));
            if (mixed)
                differences.Add($"{key[..16]} ({ids}): items of one key are held to challenge_error and to other verdicts");
            else if (erring && result.Verdict != ProofCheckVerdict.ChallengeError)
                differences.Add($"{key[..16]} ({ids}): {ProofCheckWords.Of(result.Verdict)}, expected challenge_error");
            else if (!erring && (result.Verdict != ProofCheckVerdict.Accepted || result.Export?.IsExported != true))
                differences.Add($"{key[..16]} ({ids}): {ProofCheckWords.Of(result.Verdict)}, {ProofCheckWords.Of(result.Execution)}, {result.Cause}, "
                    + $"export {result.Export?.Outcome.ToString() ?? "none"}: {result.Export?.Reason ?? ""} {Shown(result.FirstError)}");
        }

        // The package a node is tested with states the same exports: two lists of them would be two truths.
        var listed = ProofNodeGolden.Exports().ToDictionary(row => row.Id, row => row.Challenge, StringComparer.Ordinal);
        differences.AddRange(byKey.SelectMany(pair => pair.Value.Where(item => listed.ContainsKey(item.Id) && listed[item.Id] != (results[pair.Key].Export?.Sha256 ?? ProofNodeGolden.NONE))
            .Select(item => $"{pair.Key[..16]} ({item.Id}): its export is not the one the node's package states")));

        var exports = results.Values.Where(result => result.Export != null).Select(result => result.Export!).ToList();
        var elaborations = results.Values.Select(result => result.Seconds).Order().ToList();
        TestContext.Out.WriteLine($"the golden set: {items.Count} items the layer takes, {items.Select(item => item.Challenge!.Text).Distinct(StringComparer.Ordinal).Count()} challenge texts, "
            + $"{byKey.Count} challenge keys (largest key: {byKey.Values.Max(members => members.Count)} items)");
        TestContext.Out.WriteLine($"{results.Count} keys elaborated alone and exported in {seconds:F0} s, {ProofLeanData.Degree()} at a time: "
            + ProofLeanGolden.Counts(results.Values.Select(result => ProofCheckWords.Of(result.Verdict))));
        TestContext.Out.WriteLine($"a challenge's elaboration alone, seconds: median {elaborations[elaborations.Count / 2]:F1}, most {elaborations[^1]:F1}");
        TestContext.Out.WriteLine("the challenges' exports: " + ProofLeanGoldenExports.Describe(exports));
        TestContext.Out.WriteLine($"differences: {differences.Count}");
        differences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));

        var messages = results.Select(pair => (pair.Key[..16] + " (first error)", pair.Value.FirstError))
            .Concat(results.Select(pair => (pair.Key[..16] + " (export)", pair.Value.Export?.Reason ?? "")));
        var leaks = ProofLeanGoldenExports.Leaks(messages, [m_setup.Root, m_setup.Profile, ProofLeanData.Work(), .. m_setup.SearchPath]);
        TestContext.Out.WriteLine($"messages naming the machine: {leaks.Count}");
        leaks.ForEach(leak => TestContext.Out.WriteLine("  " + leak));

        WriteRows(byKey, results);
        ProofLeanGolden.Remove(folder);

        Assert.Multiple(() =>
        {
            Assert.That(results.Keys, Is.EquivalentTo(byKey.Keys), "every key elaborated once");
            Assert.That(differences, Is.Empty, "every key elaborates alone and is exported, but those of challenge_error");
            Assert.That(leaks, Is.Empty, "no kept message names the machine");
        });
    }

    #endregion

    #region Tools

    private static void WriteRows(Dictionary<string, List<ProofLeanGoldenItem>> byKey, IReadOnlyDictionary<string, ProofChallengeResult> results)
    {
        if (Environment.GetEnvironmentVariable(ProofLeanData.CHALLENGE_ROWS_VARIABLE) is not { Length: > 0 } path)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        foreach (var (key, members) in byKey.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var result = results[key];
            var row = new Dictionary<string, object?>
            {
                ["key"] = key,
                ["ids"] = members.Select(item => item.Id).Order(StringComparer.Ordinal).ToList(),
                ["verdict"] = ProofCheckWords.Of(result.Verdict),
                ["execution"] = ProofCheckWords.Of(result.Execution),
                ["seconds"] = Math.Round(result.Seconds, 3)
            };
            ProofLeanGoldenExports.Fields(result.Export, row);
            writer.Write(JsonSerializer.Serialize(row));
            writer.Write('\n');
        }
    }

    private static string Shown(string message)
    {
        var text = message.ReplaceLineEndings(" ");
        return text.Length > 200 ? text[..200] : text;
    }

    #endregion
}
