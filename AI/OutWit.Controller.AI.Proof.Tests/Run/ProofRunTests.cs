using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// <c>ProofRun</c> with machines that do what they are asked to: an honest run on pools of one, two, three and seven,
/// an answer that is lost in each of its fan-outs, a machine that leaves in each, and a cancel in each.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunTests
{
    #region Constants

    private const int ITEMS = 150;

    /// <summary>A row the set's reader refuses.</summary>
    private const int REFUSED = 20;

    private const string ACCEPTED = "ok accepted one_copy/1 confirmed verified complete";
    private const string ACCEPTED_AGAIN = "ok accepted copies/3 confirmed verified complete";
    private const string REJECTED = "ok rejected copies/3 none none complete";

    private static readonly TimeSpan SOON = TimeSpan.FromSeconds(60);

    #endregion

    #region Fields

    private ProofRunHost? m_host;

    #endregion

    #region TearDown

    [TearDown]
    public void TearDown()
    {
        m_host?.Dispose();
        m_host = null;
    }

    #endregion

    #region Honest Tests

    [TestCase(1, "ok accepted one_copy/1 unavailable unverified partial", "ok accepted one_copy/3 unavailable unverified partial", "ok rejected one_copy/3 none none partial")]
    [TestCase(2, ACCEPTED, ACCEPTED_AGAIN, REJECTED)]
    [TestCase(3, ACCEPTED, ACCEPTED_AGAIN, REJECTED)]
    [TestCase(7, ACCEPTED, ACCEPTED_AGAIN, REJECTED)]
    public async Task AnHonestRunIsSettledOnAnyPoolTest(int machines, string alone, string again, string rejected)
    {
        var host = Start(machines, attempts: 3);
        var run = await host.RunAsync(ProofRunDrive.Lines(ITEMS, attempts: 3, refused: [REFUSED]));

        // Of the accepted rows the sample takes fifty: row 0 says it is checked again where it is one of them.
        var accepted = run.Report.GetProperty("check").GetProperty("sampled_accepted").EnumerateArray().Any(index => index.GetInt32() == 0) ? again : alone;

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows, Has.Count.EqualTo(ITEMS));
            Assert.That(run.Row(0), Is.EqualTo(accepted));
            Assert.That(run.Row(1), Is.EqualTo(rejected));
            Assert.That(run.Row(REFUSED), Does.StartWith("refused:row_malformed"));
            Assert.That(run.Report.GetProperty("check").GetProperty("verdicts").GetProperty(ProofResultWords.REJECTED).GetInt32(), Is.EqualTo(Enumerable.Range(0, ITEMS).Count(ProofRunHost.IsFalse)));
            Assert.That(run.Alarms, Is.EqualTo(machines == 1 ? [ProofRunWords.MACHINES_BELOW_TWO] : Array.Empty<string>()));
            Assert.That(run.Summary("results_unbound"), Is.Zero, "the platform says the package of every result");
            Assert.That(run.Summary("lies") + run.Summary("rejected_results") + run.Summary("node_faults"), Is.Zero);
            Assert.That(host.Engine.Nodes.FanOuts, Is.EqualTo(ProofFanOut.ALL.Count));
        });
        if (machines > 1)
            Assert.That(ProofRunHost.Untrue(run).Select(row => row.Split(':')[0]), Is.EqualTo(new[] { $"{REFUSED}" }));
    }

    #endregion

    #region Lost Tests

    // A fan-out that mends another has something to send only when an answer of that one is lost too.
    [TestCase("items")]
    [TestCase("repairs", "items")]
    [TestCase("rechecks")]
    [TestCase("disputes", "rechecks")]
    [TestCase("challenges")]
    [TestCase("rechallenges", "challenges")]
    [TestCase("confirmations")]
    [TestCase("reconfirmations", "confirmations")]
    public async Task AnAnswerLostInAnyFanOutCostsNoRowItsVerdictTest(string lost, params string[] before)
    {
        var host = Start(3);
        var fanOuts = before.Append(lost).Select(word => ProofFanOut.Of(word)!).ToList();
        host.Lose(fanOuts);

        var run = await host.RunAsync(ITEMS);

        Assert.Multiple(() =>
        {
            Assert.That(ProofRunHost.Untrue(run), Is.Empty, "every row is settled, and as it is without the loss");
            foreach (var fanOut in ProofFanOut.ALL)
            {
                Assert.That(Short(run, fanOut), Is.EqualTo(fanOuts.Contains(fanOut) ? 1 : 0), $"{fanOut.Word}: a package that came back with too few answers");
            }

            Assert.That(run.Summary("lies"), Is.Zero, "a loss is no lie");
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    #endregion

    #region Leaving Tests

    [TestCase("items")]
    [TestCase("rechecks")]
    [TestCase("challenges")]
    [TestCase("confirmations")]
    public async Task AMachineThatLeavesWithItsShareIsWorkedForByTheOthersTest(string from)
    {
        var host = Start(3);
        var left = 0;
        host.Engine.Nodes.Leaves = (node, fanOut) => node == 0 && fanOut > ProofFanOut.Of(from)!.Place && Interlocked.Increment(ref left) > 0;

        var run = await host.RunAsync(ITEMS);

        Assert.Multiple(() =>
        {
            Assert.That(left, Is.GreaterThan(0), "it was given something and left");
            Assert.That(ProofRunHost.Untrue(run), Is.Empty);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    [Test]
    public async Task ARunWhoseMachinesAllLeaveFailsInWordsTest()
    {
        var host = Start(2);
        host.Engine.Nodes.Leaves = (_, fanOut) => fanOut > ProofFanOut.CHALLENGES.Place;

        var (status, variables) = await host.StartAsync(ITEMS);

        Assert.Multiple(() =>
        {
            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(status.Message, Does.Contain("All compatible nodes failed"));
            Assert.That(variables["report"].Value, Is.Null.Or.EqualTo(Guid.Empty), "no document of a run that did not end");
        });
        host.Engine.AssertNoLeak([status.Message]);
    }

    #endregion

    #region Cancel Tests

    [TestCase("items")]
    [TestCase("repairs")]
    [TestCase("rechecks")]
    [TestCase("disputes")]
    [TestCase("challenges")]
    [TestCase("rechallenges")]
    [TestCase("confirmations")]
    [TestCase("reconfirmations")]
    public async Task ACancelInAnyFanOutEndsEverythingTest(string word)
    {
        var host = Start(3);
        host.Lose([ProofFanOut.ITEMS, ProofFanOut.RECHECKS, ProofFanOut.CHALLENGES, ProofFanOut.CONFIRMATIONS]);

        // The job ends on the host when it is cancelled there; a machine ends its programs and removes its files a moment later.
        // A package that was on its way begins after its machine was told of the cancel, so it is told until every one has ended.
        var (status, variables) = await host.CancelAsync(ITEMS, ProofFanOut.Of(word)!, SOON);
        SpinWait.SpinUntil(() =>
        {
            host.Engine.Cancel();
            return host.Engine.Nodes.Ended.Count == host.Engine.Nodes.Given.Count && host.Machine.Lean.Running == 0 && !host.Engine.Temp.Left.Any();
        }, SOON);

        Assert.Multiple(() =>
        {
            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(host.Engine.Nodes.FanOuts, Is.EqualTo(ProofFanOut.Of(word)!.Place + 1), "nothing was sent after it");
            Assert.That(host.Machine.Lean.Running, Is.Zero, "no program of it runs");
            Assert.That(host.Engine.Temp.Left, Is.Empty, "and nothing of it lies on a disk");
            foreach (var document in ProofRunDocuments.ALL)
                Assert.That(variables[document].Value, Is.Null.Or.EqualTo(Guid.Empty), $"no {document} of a run that did not end");
        });
        host.Engine.AssertNoLeak([status.Message]);
    }

    #endregion

    #region Tools

    /// <summary>A pool whose programs tell the truth.</summary>
    private ProofRunHost Start(int machines, int attempts = 1)
    {
        m_host = new ProofRunHost(machines);
        m_host.TellTheTruth(attempts);
        return m_host;
    }

    /// <summary>The packages of a fan-out that came back with fewer answers than they were asked for.</summary>
    private static int Short(ProofSettledRun run, ProofFanOut fanOut)
    {
        var sent = run.Integrity.GetProperty("fan_outs")[fanOut.Place];
        return sent.GetProperty("selected").GetInt32() - sent.GetProperty("complete").GetInt32();
    }

    #endregion
}
