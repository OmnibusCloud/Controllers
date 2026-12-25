using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// A run whose machines belong to another server (<see cref="ProofTestBlobLink"/>): a blob crosses the link when
/// a package or an answer names it, and nothing else does. The run is settled as on one server.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunLinkTests
{
    #region Constants

    private const int ITEMS = 40;

    #endregion

    #region Fields

    private ProofRunHost m_host = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_host = new ProofRunHost(linked: true);
        m_host.TellTheTruth();
    }

    [TearDown]
    public void TearDown()
    {
        m_host.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public async Task ARunOverALinkIsSettledAsOnOneServerTest()
    {
        var run = await m_host.RunAsync(ITEMS);
        var link = m_host.Engine.Link!;

        Assert.Multiple(() =>
        {
            Assert.That(ProofRunHost.Untrue(run), Is.Empty);
            Assert.That(run.Alarms, Is.Empty);
            Assert.That(run.Summary("rejected_results") + run.Summary("node_faults"), Is.Zero);
            Assert.That(Confirmed(), Is.Positive, "exports went out again to be confirmed");
            Assert.That(link.Away.Ids.Where(blob => !m_host.Engine.Blobs.Holds(blob)), Is.Empty, "every blob a machine made came back");
        });
    }

    #endregion

    #region Tools

    private int Confirmed()
    {
        return m_host.Engine.Nodes.Packages.Count(package => package.Verification == ProofResultWords.CONFIRM && package.ExportBlobIds is { Count: > 1 });
    }

    #endregion
}
