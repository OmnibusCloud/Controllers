using System.Diagnostics;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Lang.Real;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet.Real;

/// <summary>
/// The golden items as an item set: the reader takes and refuses each as the language layer, asked for its
/// texts one by one, does, with the layer's refusal member for member, and groups the items by as many keys
/// as there are challenges under their open entries. The texts are not in the repository: the job "texts"
/// of the workflow fetches them.
/// </summary>
[TestFixture]
[Category(ProofLangGoldenTests.CATEGORY)]
public sealed class ProofItemSetGoldenTests
{
    #region Constants

    private const int ITEMS = 646;
    private const int REFUSED = 10;

    #endregion

    #region Golden Tests

    [Test]
    public void TheReaderSaysOfEveryGoldenItemWhatTheLanguageLayerSaysTest()
    {
        var set = ProofItemSetGolden.Set();
        var watch = Stopwatch.StartNew();
        var (rows, summary) = ProofItemSets.Read(set);
        watch.Stop();
        var texts = File.ReadLines(ProofLangData.RequireGolden()).Select(line => JsonDocument.Parse(line).RootElement).ToList();
        var groups = new HashSet<string>(StringComparer.Ordinal);

        Assert.That(rows, Has.Count.EqualTo(ITEMS).And.Count.EqualTo(texts.Count));
        Assert.Multiple(() =>
        {
            foreach (var (row, text) in rows.Zip(texts))
            {
                var expected = Layer(text, row.Index + 1, out var entries);
                var id = text.GetProperty("id").GetString()!;
                Assert.That(row.Id, Is.EqualTo(id));
                if (expected == null)
                {
                    Assert.That(row.IsAccepted, Is.True, $"{id}: {row.Refusal?.Code}");
                    groups.Add(JsonSerializer.Serialize(new[] { text.GetProperty("challenge").GetString() }.Concat(entries)));
                    continue;
                }

                Assert.That(row.Refusal?.Is(expected), Is.True, $"{id}: {row.Refusal?.Code} in {row.Refusal?.Field} at line {row.Refusal?.Line}, where the layer says {expected.Code} in {expected.Field} at line {expected.Line}");
            }
        });

        TestContext.Out.WriteLine($"{summary.Rows} rows, {summary.BytesRead} bytes, in {watch.ElapsedMilliseconds} ms: {summary.Accepted} taken in {groups.Count} challenge keys, {string.Join(", ", summary.RefusalCodes.Select(pair => $"{pair.Value} {pair.Key}"))}");
        Assert.Multiple(() =>
        {
            Assert.That(rows.Where(row => row.IsAccepted).Select(row => row.Key).Distinct().Count(), Is.EqualTo(groups.Count), "a key for each challenge under its open entries");
            Assert.That(summary.RefusalCodes, Is.EquivalentTo(new Dictionary<string, int> { [ProofRefusalCodes.COMMAND_NOT_ALLOWED] = REFUSED }));
        });
    }

    #endregion

    #region Tools

    /// <summary>What the language layer says of an item's texts, asked one by one, put as the reader puts it; null when it takes them all.</summary>
    private static ProofRefusalData? Layer(JsonElement item, int line, out List<string> entries)
    {
        entries = [];
        var challenge = ProofLangSanitizer.Challenge(item.GetProperty("challenge").GetString()!);
        if (!challenge.IsAccepted)
            return Placed(challenge.Refusal, "challenge");

        var solution = ProofLangSanitizer.Solution(challenge.Value, item.GetProperty("solution").GetString()!);
        if (!solution.IsAccepted)
            return Placed(solution.Refusal, "solution");

        foreach (var entry in ProofItemSetGolden.Entries(item))
        {
            var open = ProofLangSanitizer.Open(entry);
            if (!open.IsAccepted)
                return Placed(open.Refusal, "");

            entries.Add(open.Value.Text);
        }

        return null;

        ProofRefusalData Placed(ProofRefusalData refusal, string field)
        {
            refusal.Row = line;
            refusal.Id = item.GetProperty("id").GetString()!;
            refusal.Field = field;
            return refusal;
        }
    }

    #endregion
}
