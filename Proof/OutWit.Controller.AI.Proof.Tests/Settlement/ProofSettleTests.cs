using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The documents of a run, written from its ledger as the activity writes them: what a row says of every ending an
/// item can have, what the integrity document counts of it, what is never promised without two machines, and that
/// nothing of a document depends on when an answer came.
/// </summary>
[TestFixture]
public sealed class ProofSettleTests
{
    #region Fields

    private ProofRunRig? m_rig;

    private ProofRunDrive m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        Use(null);
    }

    [TearDown]
    public void TearDown()
    {
        m_rig?.Dispose();
        m_rig = null;
    }

    #endregion

    #region Row Tests

    [TestCase("a0", "ok accepted copies/3 confirmed verified complete")]
    [TestCase("a-", "ok accepted copies/3 unavailable unverified partial")]
    [TestCase("t; repairs a0 a0", "ok accepted copies/2 confirmed verified complete")]
    [TestCase("t; repairs a0 a1; disputes a0 a0 a0", "ok accepted dispute/3 confirmed verified complete")]
    [TestCase("a0; confirmations y t; reconfirmations y y y", "ok accepted copies/3 confirmed verified complete")]
    [TestCase("a0; confirmations y s; reconfirmations s s s", "ok accepted copies/3 refused:statement_mismatch unverified partial")]
    [TestCase("a0; confirmations k k", "ok accepted copies/3 refused:kernel_rejected unverified partial")]
    [TestCase("a0; confirmations y s; reconfirmations y s t", "ok accepted copies/3 disputed unverified disputed")]
    [TestCase("a0; confirmations y y?", "ok accepted copies/3 unavailable unverified partial", TestName = "{m}(a confirmation without a package may be the other one's machine)")]
    [TestCase("a0; confirmations y s; reconfirmations y y y?", "ok accepted copies/3 confirmed verified partial", TestName = "{m}(and where two others settle it, the row is not complete)")]
    [TestCase("a0; confirmations t t; reconfirmations t t y", "ok accepted copies/3 unavailable unverified partial")]
    [TestCase("a0; challenges e1 e2; rechallenges e1 e2 e3", "ok accepted copies/3 unavailable unverified partial")]
    [TestCase("a0; challenges e1 e2; rechallenges e1 e1 e2", "ok accepted copies/3 confirmed verified complete")]
    [TestCase("a0; challenges e1 t; rechallenges e1 e1 e1", "ok accepted copies/3 confirmed verified complete")]
    [TestCase("a0; challenges t t; rechallenges e1 t t", "ok accepted copies/3 unavailable unverified partial")]
    [TestCase("a0; challenges c c", "ok accepted copies/3 unavailable unverified partial")]
    [TestCase("a0; rechecks r r; disputes r r r", "ok rejected dispute/3 none none complete")]
    [TestCase("a0; rechecks a1 a1; disputes a0 a0 a0", "ok accepted dispute/3 confirmed verified complete")]
    [TestCase("a0; rechecks r r; disputes a0 a0 a0", "ok accepted dispute/3 confirmed verified complete")]
    [TestCase("a0; rechecks b b; disputes b b b", "ok budget dispute/3 none none complete")]
    [TestCase("a0; rechecks a- a-", "ok accepted copies/3 confirmed verified complete")]
    [TestCase("a-; rechecks a0 a0", "ok accepted copies/3 confirmed verified complete")]
    [TestCase("a0; rechecks r t; disputes r t t", "disputed:too_few_copies none dispute/0 none none disputed")]
    [TestCase("r", "ok rejected copies/3 none none complete")]
    [TestCase("r; rechecks r i; disputes r r r", "ok rejected dispute/3 none none complete")]
    [TestCase("r; rechecks i i", "ok incomplete copies/2 none none complete")]
    [TestCase("r; rechecks r i; disputes r i s", "disputed:no_majority none dispute/0 none none disputed")]
    [TestCase("r; rechecks r t; disputes t t t", "ok rejected one_copy/2 none none partial")]
    [TestCase("r; rechecks a0 a0; disputes a0 a0 a0", "ok accepted dispute/3 confirmed verified complete")]
    [TestCase("b; rechecks r r", "ok rejected copies/2 none none complete")]
    [TestCase("c", "ok challenge_error copies/3 none none complete")]
    [TestCase("t; repairs t m", "ok undetermined:timeout one_copy/1 none none partial")]
    [TestCase("u; repairs u u", "no_result:toolchain_unavailable none -/0 none none partial")]
    [TestCase("f; repairs f f", "no_result:node_refused none -/0 none none partial")]
    [TestCase("u; repairs r r", "ok rejected copies/2 none none complete")]
    [TestCase("u; repairs r i; disputes r i s", "disputed:no_majority none dispute/0 none none disputed")]
    public async Task ARowSaysWhatItsMachinesSaidTest(string script, string expected)
    {
        var run = await PlayAsync(script);
        Assert.That(run.Row(0), Is.EqualTo(expected));
    }

    [Test]
    public async Task TheRowsOfASetStandInItsOrderWithTheRefusedOnesTest()
    {
        var items = await m_run.SetAsync(ProofRunDrive.Lines(8, refused: [0, 3, 7]));
        m_run.Item = (_, index, _) => index == 4 ? "r" : null;
        await m_run.RunAsync(items);
        var run = await m_run.SettleAsync();

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.GetProperty("index").GetInt32()), Is.EqualTo(Enumerable.Range(0, 8)));
            Assert.That(run.Rows.Select(row => row.GetProperty("status").GetString() == ProofRunWords.REFUSED), Is.EqualTo(Enumerable.Range(0, 8).Select(index => index is 0 or 3 or 7)));
            Assert.That(run.Rows[1].GetProperty("id").GetString(), Is.EqualTo("i1"));
            Assert.That(run.Report.GetProperty("check").GetProperty("items").GetProperty("rows").GetInt32(), Is.EqualTo(8));
            Assert.That(run.Report.GetProperty("check").GetProperty("items").GetProperty("accepted").GetInt32(), Is.EqualTo(5));
            Assert.That(m_rig!.Stages[^1], Is.EqualTo("settled 8 rows: 4 accepted, 4 of them verified, 1 with another verdict, 3 refused by the set's rules; no alarm"));
        });
    }

    [Test]
    public async Task HeartbeatsAreInTheUnitOfTheOptionTest()
    {
        var run = await PlayAsync("a0");
        Assert.That(run.Rows[0].GetProperty("heartbeats").GetInt64(), Is.EqualTo(13), "12,345 of Lean's own count are 12.3 of the option's");
        Assert.That(run.Report.GetProperty("check").GetProperty("heartbeats").GetProperty("budget").GetInt64(), Is.EqualTo(ProofCheckOptionsRules.DEFAULT_MAX_HEARTBEATS));
    }

    [Test]
    public async Task ANativeRowIsNeverVerifiedAndRaisesNoAlarmTest()
    {
        Use(new ProofCheckOptionsData { AllowNative = true });
        var run = await PlayAsync("n0", "a1");

        Assert.Multiple(() =>
        {
            Assert.That(run.Row(0), Is.EqualTo("ok accepted copies/3 unavailable unverified partial"));
            Assert.That(run.Row(1), Is.EqualTo("ok accepted copies/3 confirmed verified complete"));
            Assert.That(run.Alarms, Is.Empty);
            Assert.That(run.Report.GetProperty("messages").EnumerateArray().Select(message => message.GetString()), Does.Contain(ProofSentences.NATIVE_ROWS));
        });
    }

    [Test]
    public async Task AnAcceptedRowTheSampleLeftOutWasNotAskedForTest()
    {
        Use(new ProofCheckOptionsData { Confirm = ProofConfirm.Sample, ConfirmRate = 0.25 });
        var run = await PlayAsync("a0", "a1", "a2", "a3", "r", "a5", "a6", "a7", "a-");
        var asked = run.Rows.Where(row => row.GetProperty("confirmation").GetProperty("result").GetString() == ProofRunWords.CONFIRMED).ToList();
        var left = run.Rows.Where(row => row.GetProperty("confirmation").GetProperty("result").GetString() == ProofRunWords.NOT_ASKED).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(asked, Has.Count.EqualTo(2), "a quarter of the seven a confirmation can judge, rounded up");
            Assert.That(left, Has.Count.EqualTo(5));
            Assert.That(left.Select(row => row.GetProperty("assurance").GetString()).Distinct(), Is.EqualTo(new[] { ProofRunWords.PARTIAL }));
            Assert.That(run.Row(8), Is.EqualTo("ok accepted copies/3 unavailable unverified partial"), "without an export it was never in the sample");
            Assert.That(run.Report.GetProperty("run").GetProperty("confirm").GetProperty("fully_confirmed").GetBoolean(), Is.False);
        });
    }

    [Test]
    public async Task RowsWithOneExportShareItsConfirmationTest()
    {
        var items = await m_run.SetAsync(ProofRunDrive.Lines(6, attempts: 3));
        m_run.Item = (_, index, _) => index < 3 ? "a1" : index == 4 ? "a5" : "a2";
        m_run.Confirm = (_, entry, _) => entry.Theorem == "t1" && entry.Solution.Sha256 == ProofRunRows.Export("export 5").Sha256 ? "s" : null;
        await m_run.RunAsync(items);
        var run = await m_run.SettleAsync();

        Assert.That(m_run.Sections[ProofFanOut.CONFIRMATIONS].Entries, Is.EqualTo(3));
        Assert.That(run.Rows.Select(row => row.GetProperty("confirmation").GetProperty("result").GetString()), Is.EqualTo(new[] { "confirmed", "confirmed", "confirmed", "confirmed", "refused", "confirmed" }));
        Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
    }

    #endregion

    #region Integrity Tests

    [Test]
    public async Task TheIntegrityDocumentCountsWhatHappenedTest()
    {
        var run = await PlayAsync("a0", "r", "r; rechecks r i; disputes r r r", "r; rechecks i i", "t; repairs t a4; disputes a4 a4 a4", "u; repairs u u", "b; rechecks r r", "a7; confirmations y s; reconfirmations y y y",
            "a8; challenges e1 e9; rechallenges e1 e1 e1", "r; rechecks r i; disputes r i s");

        Assert.Multiple(() =>
        {
            // Compared: the nine items with two answers or more, the accepted rows 0, 7 and 8 among them, which the sample of
            // the accepted re-checked; the four challenges; their four confirmations.
            Assert.That(run.Summary("compared"), Is.EqualTo(9 + 4 + 4));
            Assert.That(run.Summary("disagreements"), Is.EqualTo(3 + 1 + 1), "rows 2, 3 and 9, the challenge of row 8, the confirmation of row 7");
            Assert.That(run.Summary("agreements"), Is.EqualTo(5 + 3 + 3), "rows 0, 1, 4, 7 and 8; row 6 is a flip, which is neither");
            Assert.That(run.Summary("lies"), Is.EqualTo(1 + 1 + 1 + 1), "an incomplete in row 2, the first answer of row 3, a challenge's export, a refusal");
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(3), "rows 2 and 3, and row 7, a machine of whose confirmation lied; a challenge's export is no row's");
            Assert.That(run.Counts("repairs_by_reason"), Is.EqualTo(new[] { "toolchain_unavailable 1", "no_answer 1" }));
            Assert.That(run.Counts("no_result_by_reason"), Is.EqualTo(new[] { "toolchain_unavailable 1" }));
            Assert.That(run.Counts("execution_failures"), Is.EqualTo(new[] { "timeout 2", "unavailable 3" }));
            Assert.That(run.Disputes, Is.EqualTo(new[] { "2 outcomes_differ resolved 6", "4 copies_short resolved 4", "9 outcomes_differ no_majority 6" }));
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES, ProofRunWords.DISPUTED, ProofRunWords.CHALLENGE_EXPORT_DISAGREE }));
            Assert.That(run.Report.GetProperty("check").GetProperty("flips").GetProperty("indices").EnumerateArray().Select(index => index.GetInt32()), Is.EqualTo(new[] { 6 }));
            Assert.That(run.Integrity.GetProperty("fan_outs").GetArrayLength(), Is.EqualTo(ProofFanOut.ALL.Count));
        });
    }

    [Test]
    public async Task AFanOutWithNothingToSendIsListedWithNoPackagesTest()
    {
        var run = await PlayAsync("a0", "a1");
        Assert.That(run.Integrity.GetProperty("fan_outs").EnumerateArray().Select(fanOut =>
                $"{fanOut.GetProperty("round").GetString()} {fanOut.GetProperty("packages").GetInt32()} {fanOut.GetProperty("copies").GetInt32()} {fanOut.GetProperty("complete").GetInt32()}"),
            Is.EqualTo(new[] { "main 1 1 1", "repair 0 2 0", "main 1 2 1", "dispute 0 3 0", "main 1 2 1", "dispute 0 3 0", "main 1 2 1", "dispute 0 3 0", "dispute 0 3 0" }));
    }

    [Test]
    public async Task TheReportCountsTheBytesThatMovedTest()
    {
        var run = await PlayAsync("a0", "r");
        var moved = run.Report.GetProperty("check").GetProperty("bytes_moved");
        var sections = m_run.Sections.Values;

        Assert.Multiple(() =>
        {
            Assert.That(moved.GetProperty("packages").GetInt64(), Is.EqualTo(m_run.Sent.Sum(sent => sent.Value.Sum(package => package.EntriesBytes) * m_run.Returned[sent.Key].Count)));
            Assert.That(moved.GetProperty("results").GetInt64(), Is.EqualTo(m_run.Returned.Values.Sum(results => results.Sum(result => result.SizeBytes))));
            Assert.That(moved.GetProperty("exports_uploaded").GetInt64(), Is.EqualTo(sections.Sum(section => section.ExportedBytes)).And.Positive);
            Assert.That(moved.GetProperty("exports_downloaded").GetInt64(), Is.EqualTo(sections.Sum(section => section.FetchedBytes)).And.Positive);
        });
    }

    [Test]
    public async Task TheReportNamesTheSeedItsSampleIsMadeWithTest()
    {
        Use(new ProofCheckOptionsData { RecheckRate = 0.1 });
        var run = await PlayAsync([.. Enumerable.Repeat("r", 80)]);
        var check = run.Report.GetProperty("check");
        var seed = check.GetProperty("sample_seed").GetString()!;

        Assert.That(seed, Is.EqualTo((await ProofLedger.OpenAsync(m_run.Run, m_rig!.Blobs)).Data.Seed));
        Assert.That(check.GetProperty("sampled").EnumerateArray().Select(index => index.GetInt32()), Is.EqualTo(ProofSample.Rechecked(seed, [.. Enumerable.Range(0, 80)], 0.1)));
        Assert.That(check.GetProperty("sampled").GetArrayLength(), Is.EqualTo(ProofSample.LEAST_RECHECKS));
    }

    [Test]
    public async Task TheProvenanceNamesWhatTheRunRanWithTest()
    {
        var lines = ProofRunDrive.Lines(1).ToList();
        var run = await PlayAsync("a0");
        var profile = run.Provenance.GetProperty("profile");
        var inputs = run.Provenance.GetProperty("inputs");
        var set = Encoding.UTF8.GetBytes(lines[0] + "\n");

        Assert.Multiple(() =>
        {
            Assert.That(run.Provenance.GetProperty("controller").GetString(), Is.EqualTo(ControllerBuildInfo.VERSION));
            Assert.That(profile.GetProperty("manifest_sha256").GetString(), Is.EqualTo(ProofProfilePins.MANIFEST_SHA256));
            Assert.That(profile.GetProperty("asset_sha256").GetString(), Is.EqualTo(ProofProfilePins.Library.Archive.Sha256));
            Assert.That(run.Provenance.GetProperty("toolchain").GetProperty("archives").EnumerateObject().Select(archive => archive.Name), Is.EquivalentTo(new[] { ProofProfilePlatforms.WIN_X64, ProofProfilePlatforms.LINUX_X64, ProofProfilePlatforms.OSX_ARM64 }));
            Assert.That(inputs.GetProperty("bytes_read").GetInt64(), Is.EqualTo(set.Length));
            Assert.That(inputs.GetProperty("bytes_read_sha256").GetString(), Is.EqualTo(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(set))));
            Assert.That(run.Provenance.GetProperty("sandboxes").EnumerateArray().Select(word => word.GetString()), Is.EqualTo(new[] { ProofResultWords.NONE }));
        });
    }

    #endregion

    #region Machines Tests

    [TestCase(1, "ok accepted one_copy/3 unavailable unverified partial", "ok rejected one_copy/3 none none partial", ProofRunWords.MACHINES_BELOW_TWO)]
    [TestCase(2, "ok accepted copies/3 confirmed verified complete", "ok rejected copies/3 none none complete", "")]
    [TestCase(3, "ok accepted copies/3 confirmed verified complete", "ok rejected copies/3 none none complete", "")]
    public async Task APoolOfOneMachineIsNeverMoreThanPartialTest(int machines, string accepted, string rejected, string alarm)
    {
        m_run.Machines = machines;
        var run = await PlayAsync("a0", "r");

        Assert.That(run.Row(0), Is.EqualTo(accepted));
        Assert.That(run.Row(1), Is.EqualTo(rejected));
        Assert.That(run.Alarms, Is.EqualTo(alarm.Length == 0 ? [] : new[] { alarm }));
    }

    [Test]
    public async Task WithoutThePlatformsWordNothingIsCompleteTest()
    {
        m_run.IsBound = false;
        var run = await PlayAsync("a0", "r", "t; repairs r r", "r; rechecks r i; disputes r r r", "t; repairs t t");

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.GetProperty("assurance").GetString()), Has.None.EqualTo(ProofRunWords.COMPLETE));
            Assert.That(run.Rows.Select(row => row.GetProperty("counted").GetString()), Has.None.EqualTo(ProofRunWords.VERIFIED));
            Assert.That(run.Report.GetProperty("run").GetProperty("binding").GetString(), Is.EqualTo(ProofRunWords.UNBOUND));
            Assert.That(run.Alarms, Does.Contain(ProofRunWords.NOT_BOUND).And.Contain(ProofRunWords.MACHINES_BELOW_TWO));
            Assert.That(run.Summary("results_bound"), Is.Zero);
            Assert.That(run.Summary("results_unbound"), Is.EqualTo(m_run.Returned.Values.Sum(results => results.Count)));
            Assert.That(run.Summary("lies"), Is.Zero, "equal answers nobody can tell apart convict no one");
        });
    }

    #endregion

    #region Plan Tests

    // What the machines say, and the fan-out whose packages the script never had: a run that was to look again and did not is not settled as one that did.
    [TestCase("t; repairs r r", "repairs")]
    [TestCase("a0", "rechecks")]
    [TestCase("r", "rechecks")]
    [TestCase("r; rechecks r i", "disputes")]
    [TestCase("a0; confirmations j j", "reviews")]
    public async Task ARunThatDidNotSendWhatItsPlanMadeIsNotSettledTest(string script, string unsent)
    {
        m_run.Unsent.Add(ProofFanOut.ALL.Single(fanOut => fanOut.Word == unsent));

        var fault = Assert.ThrowsAsync<InvalidOperationException>(() => PlayAsync(script))!;

        Assert.That(fault.Message, Does.Contain($"'{unsent}'").And.Contain("row 0"));
        await Task.CompletedTask;
    }

    #endregion

    #region Order Tests

    [Test]
    public async Task TheOrderOfArrivalChangesNoByteOfAnyDocumentTest()
    {
        var script = new ProofRunScript(
        [
            "a0", "r", "r; rechecks r i; disputes r r i", "t; repairs a3 a-; disputes a3 a3 a-", "b; rechecks r b; disputes r r b", "a5; confirmations y s; reconfirmations y s y", "a6; challenges e1 e2; rechallenges e1 e2 e1",
            "i; rechecks i I; disputes i I I", "t; repairs t m", "a9; confirmations d y; reconfirmations y d y"
        ]);
        var items = await m_run.SetAsync(ProofRunDrive.Lines(script.Items, refused: [2]));
        script.Play(m_run);
        await m_run.RunAsync(items);
        var run = await m_run.SettleAsync();

        for (var seed = 0; seed < 5; seed++)
        {
            var again = await m_run.SettleAsync(await m_run.AgainAsync(items, new Random(seed)));
            foreach (var word in ProofRunDocuments.ALL)
                Assert.That(again.Text(word), Is.EqualTo(run.Text(word)), word);
        }
    }

    [Test]
    public async Task ALedgerSettledTwiceGivesTheSameDocumentsTest()
    {
        await PlayAsync("a0", "r", "t; repairs t t");
        var files = Files();
        var (one, other) = (await m_run.SettleAsync(), await m_run.SettleAsync());
        Assert.That(ProofRunDocuments.ALL.Where(word => one.Text(word) != other.Text(word)), Is.Empty);
        Assert.That(Files(), Is.EqualTo(files), "the working files are gone");
    }

    #endregion

    #region Failure Tests

    [Test]
    public async Task ARunIsSettledOnceAndWhenItIsWholeTest()
    {
        var items = await m_run.SetAsync(ProofRunDrive.Lines(2));
        await m_run.RunAsync(items, ProofFanOut.CONFIRMATIONS);
        Assert.That(() => ProofSettle.RunAsync(m_run.Run, m_rig!.Call), Throws.InvalidOperationException.With.Message.EqualTo("The run cannot be settled yet: its next fan-out is 'reconfirmations'."));
        Assert.That(async () => (await ProofLedger.OpenAsync(m_run.Run, m_rig!.Blobs)).Document(ProofRunDocuments.REPORT), Throws.InvalidOperationException.With.Message.Contains("not settled yet"));

        await m_run.RunAsync(items);
        var settled = await ProofSettle.RunAsync(m_run.Run, m_rig!.Call);
        Assert.That(() => ProofSettle.RunAsync(settled, m_rig.Call), Throws.InvalidOperationException.With.Message.EqualTo("The run is settled already."));
        Assert.That(() => ProofPlan.RunAsync(settled, ProofFanOut.REPAIRS, m_rig.Call), Throws.InvalidOperationException.With.Message.Contains("The run is settled"));

        var ledger = (await ProofLedger.OpenAsync(settled, m_rig.Blobs)).Data;
        Assert.That(ledger.Sections, Is.Empty, "the ledger a finished job's variable names holds no answer");
    }

    [TestCase(3)]
    [TestCase(5)]
    public async Task ALedgerOfAnotherSetIsNotSettledTest(int items)
    {
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(4)));
        var ledger = await ProofLedger.OpenAsync(m_run.Run, m_rig!.Blobs);
        ledger.Data.ItemsBlobId = await m_run.SetAsync(ProofRunDrive.Lines(items));
        var other = await ledger.StoreAsync(m_rig.Folder);
        var files = Files();

        Assert.That(() => ProofSettle.RunAsync(other, m_rig.Call), Throws.InvalidOperationException.With.Message.EqualTo("The run's ledger was not made from this item set: they do not hold the same items."));
        Assert.That(Files(), Is.EqualTo(files));
    }

    [Test]
    public async Task ACancelledJobEndsASettlementTest()
    {
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(4)));
        m_rig!.Cancellation = new CancellationToken(canceled: true);
        var files = Files();
        Assert.That(() => ProofSettle.RunAsync(m_run.Run, m_rig.Call), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(Files(), Is.EqualTo(files));
    }

    #endregion

    #region Tools

    private void Use(ProofCheckOptionsData? options)
    {
        m_rig?.Dispose();
        m_rig = new ProofRunRig(options);
        m_run = new ProofRunDrive(m_rig);
    }

    /// <summary>What lies in the rig's folder: an activity has one of its own, which goes with it, and here the intakes' records stay.</summary>
    private string[] Files()
    {
        return [.. Directory.GetFileSystemEntries(m_rig!.Folder).Order(StringComparer.Ordinal)];
    }

    private async Task<ProofSettledRun> PlayAsync(params string[] lines)
    {
        var script = new ProofRunScript(lines);
        script.Play(m_run);
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(script.Items)));
        return await m_run.SettleAsync();
    }

    #endregion
}
