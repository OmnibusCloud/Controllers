using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// Machines that return something else than an answer to what they were given: another package's answer, rows no node
/// writes, sizes and numbers out of any bound, blobs that are not there. The server refuses the whole answer, says by
/// which rule, and asks two other machines; every row of the run is as in an honest one, and no alarm is raised.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunLyingResultsTests : ProofRunLyingTestBase
{
    #region Constants

    /// <summary>Enough for every machine of the pool to have two packages of items.</summary>
    private const int MANY = 400;

    #endregion

    #region Package Tests

    /// <summary>One machine has several packages and answers each with its answer to the first: the platform says which package a result came back for.</summary>
    [Test]
    public async Task OneAnswerForSeveralPackagesAnswersOneTest()
    {
        ProofResultBatchData? first = null;
        Liars.In(ProofFanOut.ITEMS, work => Task.FromResult<ProofResultBatchData?>((Interlocked.CompareExchange(ref first, work.Result, null) ?? first).Clone()));

        var run = await RunAsync(items: MANY);

        Assert.That(Liars.Told, Is.GreaterThan(1), "the machine had several packages");
        AssertMended(run, ProofRunRefusals.OTHER_PACKAGE, Liars.Told - 1);
    }

    /// <summary>An answer under the ticket of a package another machine has, or under one that no package has.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnAnswerUnderAnotherTicketAnswersNothingTest(bool isOfTheRun)
    {
        var packages = Host.Engine.Nodes.Packages;
        Liars.In(ProofFanOut.ITEMS, async work =>
        {
            SpinWait.SpinUntil(() => packages.Any(package => package.Ticket != work.Package.Ticket), TimeSpan.FromSeconds(30));
            var ticket = isOfTheRun ? packages.First(package => package.Ticket != work.Package.Ticket).Ticket : ProofTickets.New();
            var answer = await Host.ForgeAsync<ProofCheckRowData>(work, ProofPackageKind.Rows, row => row.Row.Ticket = ticket);
            answer.Ticket = ticket;
            return answer;
        });

        AssertMended(await RunAsync(), isOfTheRun ? ProofRunRefusals.OTHER_PACKAGE : ProofRunRefusals.UNKNOWN_TICKET, Liars.Told);
    }

    #endregion

    #region Reference Tests

    private static IEnumerable<TestCaseData> References()
    {
        yield return Reference("more rows than any package has", ProofRunRefusals.CONTENT, result => result.ResultCount = int.MaxValue);
        yield return Reference("fewer than none", ProofRunRefusals.CONTENT, result => result.ResultCount = int.MinValue);
        yield return Reference("more bytes than there are", ProofRunRefusals.UNREADABLE, result => result.SizeBytes = long.MaxValue);
        yield return Reference("no blob", ProofRunRefusals.UNREADABLE, result => result.ResultsBlobId = Guid.Empty);
        yield return Reference("a blob that is not there", ProofRunRefusals.UNREADABLE, result => result.ResultsBlobId = Guid.NewGuid());
        yield return Reference("another blob's digest", ProofRunRefusals.UNREADABLE, result => result.Sha256 = ProofRunRows.Digest("another"));
        yield return Reference("no digest", ProofRunRefusals.UNREADABLE, result => result.Sha256 = null!);
        yield return Reference("a path for a digest", ProofRunRefusals.UNREADABLE, result => result.Sha256 = "/home/somebody/results");
        yield return Reference("no word of the exports its rows have", ProofRunRefusals.CONTENT, result => result.ExportBlobIds = null);
        yield return Reference("another export for one of its rows'", ProofRunRefusals.CONTENT, result => result.ExportBlobIds![0] = Guid.NewGuid());
        yield return Reference("an export for every number there is", ProofRunRefusals.CONTENT, result => result.ExportBlobIds!.AddRange(Enumerable.Range(0, 100_000).Select(_ => Guid.NewGuid())));
        yield return Reference("a code no node has", ProofRunRefusals.CONTENT, result => result.FaultCode = new string('x', 1 << 20));
    }

    /// <summary>What a machine says of its rows is absurd.</summary>
    [TestCaseSource(nameof(References))]
    public async Task AnAbsurdReferenceIsRefusedTest(string reason, Action<ProofResultBatchData> change)
    {
        Liars.In(ProofFanOut.ITEMS, work =>
        {
            var answer = work.Result.Clone();
            change(answer);
            return Task.FromResult<ProofResultBatchData?>(answer);
        });

        AssertMended(await RunAsync(), reason, Liars.Told);
    }

    #endregion

    #region Row Tests

    private static IEnumerable<TestCaseData> Rows()
    {
        yield return Row("a message of a hundred megabytes", ProofRunRefusals.UNREADABLE, rows => rows[0].Row.Error = new ProofErrorData { Line = 1, Message = new string('m', 100 << 20) });
        yield return Row("a verdict of its own", ProofRunRefusals.CONTENT, rows => rows[0].Row.Verdict = "proved");
        yield return Row("more heartbeats than the budget could give", ProofRunRefusals.CONTENT, rows => rows[0].Row.Heartbeats = long.MaxValue);
        yield return Row("a time that is no number", ProofRunRefusals.CONTENT, rows => rows[0].Row.Seconds = double.NaN);
        yield return Row("a folder in a message", ProofRunRefusals.CONTENT, rows => ProofRunLiars.Reject(rows[0], "/home/somebody/proof.lean:1:1: error"));
        yield return Row("a row too many", ProofRunRefusals.CONTENT, rows => rows.Add(rows[0].Clone()));
        yield return Row("a row too few", ProofRunRefusals.CONTENT, rows => rows.RemoveAt(0));
        yield return Row("one row for two items", ProofRunRefusals.CONTENT, rows => rows[1] = rows[0].Clone());
        yield return Row("an item nobody asked it about", ProofRunRefusals.CONTENT, rows => rows[0].Row.Index = 100_000);
        yield return Row("no row at all", ProofRunRefusals.CONTENT, rows => rows.Clear());
    }

    /// <summary>The rows are none a node's code writes of the package: one of them is enough, and the answer is refused whole.</summary>
    [TestCaseSource(nameof(Rows))]
    public async Task AnswersWithAnAbsurdRowAreRefusedTest(string reason, Action<object> change)
    {
        Liars.In(ProofFanOut.ITEMS, async work =>
        {
            var rows = ProofNodeRig.Rows<ProofCheckRowData>(Host.Engine.Blobs, work.Result, ProofPackageKind.Rows);
            change(rows);
            return await Host.AnswerAsync(work, ProofPackageKind.Rows, rows);
        });

        AssertMended(await RunAsync(), reason, Liars.Told);
    }

    #endregion

    #region Tools

    private static TestCaseData Reference(string name, string reason, Action<ProofResultBatchData> change)
    {
        return new TestCaseData(reason, change).SetName($"{{m}}({name})");
    }

    private static TestCaseData Row(string name, string reason, Action<List<ProofCheckRowData>> change)
    {
        return new TestCaseData(reason, (Action<object>)(rows => change((List<ProofCheckRowData>)rows))).SetName($"{{m}}({name})");
    }

    /// <summary>The refusals are counted by their rule, the items went to two others, and every row is as in an honest run.</summary>
    private static void AssertMended(ProofSettledRun run, string reason, int refused)
    {
        Assert.Multiple(() =>
        {
            Assert.That(run.Counts("rejected"), Is.EqualTo(new[] { $"{reason} {refused}" }));
            Assert.That(run.Counts("repairs_by_reason"), Is.EqualTo(new[] { $"{reason} {run.Summary("repairs")}" }));
            Assert.That(ProofRunHost.Untrue(run), Is.Empty);
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    #endregion
}
