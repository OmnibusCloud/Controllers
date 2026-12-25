using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A package of items on a node, the toolchain's programs stood in for: every item has its row under its
/// index and its ticket, with the verdict, the place of its first error in its own text and the export of an
/// accepted one as a blob of its own; a small package runs each item in a fresh process and a larger one
/// through pooled processes; the run's options reach the items.
/// </summary>
[TestFixture]
public sealed class ProofPackageTaskCheckTests
{
    #region Constants

    private const int DEGREE = 4;

    #endregion

    #region Row Tests

    [Test]
    public async Task ASmallPackageRunsEachItemInAFreshProcessAndSendsItsExportTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(3));

        var result = await rig.CheckAsync(package);
        var rows = rig.Rows<ProofCheckRowData>(result, ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ticket, Is.EqualTo(package.Ticket));
            Assert.That(result.ResultCount, Is.EqualTo(3));
            Assert.That(result.Degree, Is.EqualTo(3), "no more processes than items");
            Assert.That(result.Kills, Is.Zero);
            Assert.That(result.Restarts, Is.Zero);
            Assert.That(result.PeakBytes, Is.EqualTo(3 << 20), "the largest of any process of the package");
            Assert.That(rig.Lean.Pools, Is.Empty);
            Assert.That(rig.Lean.Checks, Has.Count.EqualTo(3));
            Assert.That(rig.Lean.Agains, Is.Empty, "the module is written by the item's own run");
            Assert.That(rows.Select(row => row.Row.Index), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(rig.Blobs.Count, Is.EqualTo(1 + 3 + 1), "the package, the exports, the rows");
            Assert.That(result.ExportBlobIds, Is.EqualTo(rows.Select(row => row.Export!.BlobId)));
            Assert.That(ProofTestBlobWalk.Find(result), Is.EquivalentTo(rig.Blobs.Ids.Where(blob => blob != package.EntriesBlobId)), "a server finds every blob the machine made");
            Assert.That(rig.Blobs.Asked, Is.EqualTo(new[] { package.EntriesBlobId }));
            Assert.That(rig.Left, Is.EqualTo(new[] { ProofPackageTask<ProofItemData>.ROWS_FILE }), "an item's folder goes with the item");
        });

        foreach (var (row, export) in rows.Select(row => (row.Row, row.Export)))
        {
            Assert.Multiple(() =>
            {
                Assert.That(row.Id, Is.EqualTo($"item-{row.Index}"));
                Assert.That(row.Ticket, Is.EqualTo(package.Ticket));
                Assert.That(row.Status, Is.EqualTo(ProofRunWords.OK));
                Assert.That(row.Verdict, Is.EqualTo(ProofResultWords.ACCEPTED));
                Assert.That(row.Execution, Is.EqualTo(ProofResultWords.COMPLETED));
                Assert.That(row.Path, Is.EqualTo(ProofResultWords.FRESH));
                Assert.That(row.Error, Is.Null);
                Assert.That(row.Axioms, Is.EqualTo(new[] { "Classical.choice", "Quot.sound", "propext" }), "each once, in order");
                Assert.That(row.Heartbeats, Is.EqualTo(12_345));
                Assert.That(row.Seconds, Is.EqualTo(ProofNodeLeanFake.SECONDS));
                Assert.That(row.ExportSha256, Is.EqualTo(export!.Sha256));
                Assert.That(row.ExportBytes, Is.EqualTo(export.Bytes));
                Assert.That(rig.ExportText(export), Is.EqualTo(ProofNodeLeanFake.ExportText($"item {row.Index}")));
                Assert.That(export.BlobBytes, Is.LessThan(export.Bytes), "an export travels packed");
            });
        }
    }

    [Test]
    public async Task AnAnswerNamesTheExportsItsRowsHaveTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Judge = index => index != 1 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Rejected, error: "linarith failed") : null;

        var one = await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(3)));
        var none = await rig.CheckAsync(await rig.ItemsAsync([ProofNodeRig.Items(1)[0]]));

        Assert.That(one.ExportBlobIds, Is.EqualTo(new[] { rig.Rows<ProofCheckRowData>(one, ProofPackageKind.Rows)[1].Export!.BlobId }));
        Assert.That((none.FaultCode, none.ExportBlobIds), Is.EqualTo(("", (List<Guid>?)null)), "no item was accepted");
    }

    [Test]
    public async Task ALargerPackageGoesThroughPooledProcessesAndItsAcceptedItemsRunAgainForTheirExportsTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Judge = index => index % 3 == 0 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Rejected, error: "linarith failed") : null;
        var package = await rig.ItemsAsync(ProofNodeRig.Items(ProofPackageTaskCheck.POOL_ITEMS * DEGREE + 1));

        var result = await rig.CheckAsync(package);
        var rows = rig.Rows<ProofCheckRowData>(result, ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(rig.Lean.Pools.Single().Degree, Is.EqualTo(DEGREE));
            Assert.That(rig.Lean.Pools.Single().MemoryCap, Is.EqualTo(ProofPackageTaskCheck.MEMORY_CAP));
            Assert.That(rig.Lean.OwnCaps, Is.Zero, "the pool's cap holds for its items");
            Assert.That(rig.Lean.Checks, Is.Empty);
            Assert.That(rig.Lean.Agains, Has.Count.EqualTo(6), "the accepted ones");
            Assert.That(rows.Select(row => row.Row.Path), Has.All.EqualTo(ProofResultWords.POOL));
            Assert.That(rows.Where(row => row.Export != null).Select(row => row.Row.Index), Is.EqualTo(new[] { 1, 2, 4, 5, 7, 8 }));
            Assert.That(rows.Where(row => row.Row.Verdict == ProofResultWords.REJECTED).Select(row => row.Row.Index), Is.EqualTo(new[] { 0, 3, 6 }));
            Assert.That(rig.Lean.Most, Is.LessThanOrEqualTo(DEGREE));
            Assert.That(rig.Left, Is.EqualTo(new[] { ProofPackageTask<ProofItemData>.ROWS_FILE }));
        });
    }

    [Test]
    public async Task AnErrorStandsAtItsPlaceInTheItemsOwnTextTest()
    {
        using var rig = new ProofNodeRig();
        var items = ProofNodeRig.Items(4);
        foreach (var item in items)
            item.Solution = "by\n  have h := 1\n  norm_num";

        var solution = ProofCheckItem.Of(items[0], 200_000).Assembly!.Solution;
        var places = new[] { (solution.First + 1, 2), (solution.First - 1, 7), (solution.Last + 1, 3), (0, 0) };
        rig.Lean.Judge = index => index == 3
            ? null
            : ProofNodeLeanFake.Result(ProofCheckVerdict.Rejected, error: "it fails", line: places[index].Item1, column: places[index].Item2);

        var rows = rig.Rows<ProofCheckRowData>(await rig.CheckAsync(await rig.ItemsAsync(items)), ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That((rows[0].Row.Error!.Line, rows[0].Row.Error!.Column), Is.EqualTo((2, 2)), "the second line of the solution");
            Assert.That((rows[1].Row.Error!.Line, rows[1].Row.Error!.Column), Is.EqualTo((1, 0)), "before the solution is at its start");
            Assert.That((rows[2].Row.Error!.Line, rows[2].Row.Error!.Column), Is.EqualTo((3, 0)), "behind it is at its last line");
            Assert.That(rows[0].Row.Error!.Message, Is.EqualTo("it fails"));
            Assert.That(rows[0].Row.ErrorKind, Is.EqualTo(ProofCheckWords.Of(ProofCheckErrorKind.TacticFailed)));
            Assert.That(rows[0].Row.Errors, Is.EqualTo(1));
            Assert.That(rows[3].Row.Error, Is.Null);
        });
    }

    [Test]
    public async Task AnItemTheSanitizerRefusesHasItsRowAndNoProcessTest()
    {
        using var rig = new ProofNodeRig();
        var items = ProofNodeRig.Items(3);
        items[1].Solution = "by\n  run_cmd Lean.logInfo \"x\"";

        var rows = rig.Rows<ProofCheckRowData>(await rig.CheckAsync(await rig.ItemsAsync(items)), ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(rows[1].Row.Status, Is.EqualTo(ProofRunWords.REFUSED));
            Assert.That(rows[1].Row.Code, Is.Not.Empty);
            Assert.That(rows[1].Row.Verdict, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(rows[1].Row.Execution, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(rows[1].Row.Path, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(rows[1].Export, Is.Null);
            Assert.That(rows.Select(row => row.Row.Verdict), Is.EqualTo(new[] { ProofResultWords.ACCEPTED, ProofResultWords.NONE, ProofResultWords.ACCEPTED }));
            Assert.That(rig.Lean.Checks, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task AnAcceptedItemWithoutAnExportKeepsItsVerdictTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Unexported = index => index == 1;

        var rows = rig.Rows<ProofCheckRowData>(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(2))), ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(rows[1].Row.Verdict, Is.EqualTo(ProofResultWords.ACCEPTED));
            Assert.That(rows[1].Export, Is.Null);
            Assert.That(rows[1].Row.ExportSha256, Is.Null);
            Assert.That(rows[1].Row.ExportBytes, Is.Null);
            Assert.That(rows[0].Export, Is.Not.Null);
            Assert.That(rig.Log.Text, Does.Contain("has no export"));
        });
    }

    [Test]
    public async Task AnItemACapEndedIsARowAndCountedTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Judge = index => index switch
        {
            0 => ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Timeout),
            1 => ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.MemoryCap),
            2 => ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, ProofCheckCause.Signal),
            _ => null
        };

        var result = await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(4)));
        var rows = rig.Rows<ProofCheckRowData>(result, ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Row.Execution), Is.EqualTo(new[] { ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.CRASHED, ProofResultWords.COMPLETED }));
            Assert.That(rows.Select(row => row.Row.Verdict), Is.EqualTo(new[] { ProofResultWords.UNDETERMINED, ProofResultWords.UNDETERMINED, ProofResultWords.UNDETERMINED, ProofResultWords.ACCEPTED }));
            Assert.That(result.Kills, Is.EqualTo(2));
        });
    }

    #endregion

    #region Option Tests

    [Test]
    public async Task TheRunsOptionsReachTheItemsTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(1));
        package.Options = new ProofCheckOptionsData { MaxHeartbeats = 300_000, HardCapSeconds = 90, PermittedAxioms = ["propext"], AllowNative = true };

        await rig.CheckAsync(package);
        var item = rig.Lean.Checks.Single();

        Assert.Multiple(() =>
        {
            Assert.That(item.Assembly.Text, Does.Contain("maxHeartbeats 300000"));
            Assert.That(item.HardCap, Is.EqualTo(TimeSpan.FromSeconds(90)));
            Assert.That(item.PermittedAxioms, Is.EquivalentTo(new[] { "propext" }));
            Assert.That(item.AllowNative, Is.True);
            Assert.That(item.MemoryCap, Is.EqualTo(ProofPackageTaskCheck.MEMORY_CAP));
        });
    }

    [Test]
    public async Task OptionsThatWereNotResolvedGetTheirDefaultsAndNeverNoBudgetTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(1));
        package.Options = new ProofCheckOptionsData();

        await rig.CheckAsync(package);
        var item = rig.Lean.Checks.Single();

        Assert.Multiple(() =>
        {
            Assert.That(item.Assembly.Text, Does.Contain($"maxHeartbeats {ProofCheckOptionsRules.DEFAULT_MAX_HEARTBEATS}"));
            Assert.That(item.Assembly.Text, Does.Not.Contain("maxHeartbeats 0"));
            Assert.That(item.HardCap, Is.EqualTo(TimeSpan.FromSeconds(ProofCheckOptionsRules.DEFAULT_HARD_CAP_SECONDS)));
        });
    }

    [Test]
    public async Task APackageToCheckAgainIsTakenTooTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(1));
        package.Verification = ProofResultWords.RECHECK;

        Assert.That((await rig.CheckAsync(package)).FaultCode, Is.Empty);
    }

    #endregion

    #region Progress Tests

    [Test]
    public async Task ThePreparationIsTheProgressFirstAndThenTheItemsTest()
    {
        using var rig = new ProofNodeRig();

        await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(5)));
        var reports = rig.Reports.ToList();
        var stages = reports.Select(report => report.Stage).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(reports.Select(report => report.Fraction), Is.Ordered, "a picture never goes back");
            Assert.That(reports[^1].Fraction, Is.EqualTo(1).Within(1e-9));
            Assert.That(stages[^1], Is.EqualTo("5/5 proofs checked, 5/5 exported"));
            Assert.That(stages.FindIndex(stage => stage.Contains("fetching Lean", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(0));
            Assert.That(stages.FindLastIndex(stage => stage.StartsWith("preparing", StringComparison.Ordinal)), Is.LessThan(stages.FindIndex(stage => stage.StartsWith("5/5", StringComparison.Ordinal))));
        });
    }

    [Test]
    public async Task AProfileThatIsHeldIsNotPreparedAgainTest()
    {
        using var rig = new ProofNodeRig();
        await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)));
        var requests = rig.Server.Requests.Count;

        await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)));

        Assert.Multiple(() =>
        {
            Assert.That(requests, Is.GreaterThan(0));
            Assert.That(rig.Server.Requests, Has.Count.EqualTo(requests));
            Assert.That(rig.Tools.Modules, Is.EqualTo(1));
            Assert.That(rig.Tools.Loops, Is.EqualTo(1));
        });
    }

    #endregion
}
