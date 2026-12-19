using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Controller.AI.Proof.Tests.Node.Real;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Run.Real;

/// <summary>
/// A whole run with Lean: some of the golden package go through <c>ProofRun</c> as it is shipped, the engine, Grid and
/// three nodes of one machine, and the four documents say what the committed lists say: each item its verdict, each
/// accepted one the export the golden jobs made, confirmed by two. Every ending an item can have without running
/// into its cap is among them. The engine's local host ends a job after 300 seconds, so they are few. The documents
/// are kept where the workflow says.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofNodeReal.RUN)]
[NonParallelizable]
public sealed class ProofRunGoldenTests
{
    #region Constants

    /// <summary>The variable that names the folder the documents are kept in.</summary>
    public const string DOCUMENTS_VARIABLE = "PROOF_RUN_DOCUMENTS";

    private const int MACHINES = 3;

    /// <summary>
    /// The items, by their places in the golden package: incomplete, accepted, a statement mismatch, accepted, rejected,
    /// a challenge that does not elaborate, accepted, axioms the node refuses, and an axiom the server refuses before it
    /// sends anything.
    /// </summary>
    private static readonly int[] PLACES = [9, 10, 11, 12, 13, 14, 18, 26, 28];

    #endregion

    #region Golden Tests

    [Test]
    public async Task ARunWithLeanSaysWhatTheListsSayTest()
    {
        using var engine = ProofNodeReal.Require(MACHINES);
        var listed = ProofLeanGolden.Listed();
        var package = ProofNodeGolden.Items();
        var items = PLACES.Select(place => package[place]).ToList();
        var exports = PLACES.Select(place => ProofNodeGolden.Exports()[place].Item).ToList();
        var set = await engine.Blobs.UploadBytesAsync(Encoding.UTF8.GetBytes(string.Concat(items.Select(item => Line(item, listed[item.Id]["expect"]) + "\n"))), "items.jsonl");
        var options = new ProofCheckOptionsData { MaxHeartbeats = ProofLeanGolden.BUDGET, HardCapSeconds = (int)ProofLeanData.DEFAULT_HARD_CAP.TotalSeconds };

        var watch = Stopwatch.StartNew();
        var (status, variables) = await engine.ScriptAsync("ProofRun", set, options);
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{items.Count} items on {MACHINES} machines in {watch.Elapsed.TotalSeconds:F0} s"));
        foreach (var line in engine.Log.Lines.Select(line => line.Text).Where(line => line.StartsWith("Proof: ", StringComparison.Ordinal)))
            TestContext.Out.WriteLine("    " + line);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        var run = ProofSettledRun.Of(variables, engine.Blobs);
        Keep(run);

        Assert.Multiple(() =>
        {
            foreach (var (item, row) in items.Zip(run.Rows))
            {
                Assert.That(Word(row), Is.EqualTo(listed[item.Id]["expect"]), item.Id);
                Assert.That(row.GetProperty("export_sha256").GetString() ?? ProofNodeGolden.NONE, Is.EqualTo(exports[row.GetProperty("index").GetInt32()]), item.Id);
                Assert.That(run.Row(row.GetProperty("index").GetInt32()), Does.EndWith(Word(row) == ProofResultWords.ACCEPTED ? " confirmed verified complete" : " none none complete"), item.Id);
                Assert.That(row.GetProperty("expected_agreement").GetString(), Is.Not.EqualTo(ProofRunWords.DISAGREE), item.Id);
            }

            Assert.That(run.Rows.Select(Word).Distinct(), Is.EquivalentTo(new[]
            {
                ProofResultWords.ACCEPTED, ProofResultWords.REJECTED, ProofResultWords.INCOMPLETE, ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.CHALLENGE_ERROR, ProofResultWords.AXIOMS_REFUSED
            }));
            Assert.That(run.Rows.Count(row => row.GetProperty("status").GetString() == ProofRunWords.REFUSED), Is.EqualTo(1), "one was never sent");
            Assert.That(run.Alarms, Is.Empty);
            Assert.That(run.Provenance.GetRawText(), Does.Contain(ProofProfilePins.ID));
            Assert.That(engine.Temp.Left, Is.Empty);
            Assert.That(ProofNodeReal.Running(engine), Is.Empty);
        });
        engine.AssertNoLeak(ProofRunDocuments.ALL.Select(run.Text));
    }

    #endregion

    #region Tools

    /// <summary>An item as a lab writes it, its verdict of the list as the label.</summary>
    private static string Line(ProofItemData item, string expect)
    {
        return ProofItemSets.Line(item.Id, $",\"open\":{JsonSerializer.Serialize(item.Open)},\"expected\":\"{(expect == ProofResultWords.ACCEPTED ? ProofResultWords.ACCEPTED : ProofRunWords.NOT_ACCEPTED)}\"",
            item.Challenge, item.Solution);
    }

    /// <summary>The word a row is compared with the golden list by; an item the server refused has the list's word for its axiom.</summary>
    private static string Word(JsonElement row)
    {
        return ProofNodeGolden.Word(new ProofResultData
        {
            Status = row.GetProperty("status").GetString()!,
            Code = row.GetProperty("code").GetString()!,
            Execution = row.GetProperty("execution").GetString()!,
            Verdict = row.GetProperty("verdict").GetString()!
        });
    }

    private static void Keep(ProofSettledRun run)
    {
        if (Environment.GetEnvironmentVariable(DOCUMENTS_VARIABLE) is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        foreach (var word in ProofRunDocuments.ALL)
            File.WriteAllBytes(Path.Combine(folder, ProofRunDocuments.FileName(word)), run.Images[word]);
    }

    #endregion
}
