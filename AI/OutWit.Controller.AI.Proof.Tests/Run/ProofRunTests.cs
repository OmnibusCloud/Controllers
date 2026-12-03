using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// <c>ProofRun</c> with machines that do what they are asked to: an honest run on pools of one, two and three, a
/// package that is lost in each of its fan-outs, a machine that leaves, and a cancel.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunTests
{
    #region Constants

    private const string ACCEPTED = "ok accepted one_copy/1 confirmed verified complete";
    private const string REJECTED = "ok rejected copies/3 none none complete";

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

    [TestCase(1, "ok accepted one_copy/1 unavailable unverified partial", "ok rejected one_copy/3 none none partial")]
    [TestCase(2, ACCEPTED, REJECTED)]
    [TestCase(3, ACCEPTED, REJECTED)]
    [TestCase(7, ACCEPTED, REJECTED)]
    public async Task AnHonestRunIsSettledOnAnyPoolTest(int machines, string accepted, string rejected)
    {
        var host = Start(machines);
        var run = await host.RunAsync(ProofRunDrive.Lines(150, attempts: 3, refused: [20]));

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows, Has.Count.EqualTo(150));
            Assert.That(run.Row(0), Is.EqualTo(accepted));
            Assert.That(run.Row(1), Is.EqualTo(rejected));
            Assert.That(run.Row(20), Does.StartWith("refused:row_malformed"));
            Assert.That(run.Report.GetProperty("check").GetProperty("verdicts").GetProperty(ProofResultWords.REJECTED).GetInt32(), Is.EqualTo(15));
            Assert.That(run.Alarms, Is.EqualTo(machines == 1 ? [ProofRunWords.MACHINES_BELOW_TWO] : Array.Empty<string>()));
            Assert.That(run.Summary("results_unbound"), Is.Zero, "the platform says the package of every result");
            Assert.That(host.Engine.Nodes.FanOuts, Is.EqualTo(ProofFanOut.ALL.Count));
        });
    }

    #endregion

    #region Tools

    /// <summary>A pool on which every tenth item is rejected.</summary>
    private ProofRunHost Start(int machines)
    {
        m_host = new ProofRunHost(machines);
        m_host.Machine.Lean.Judge = index => index % 10 == 1 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Rejected, error: "linarith failed") : null;
        return m_host;
    }

    #endregion
}
