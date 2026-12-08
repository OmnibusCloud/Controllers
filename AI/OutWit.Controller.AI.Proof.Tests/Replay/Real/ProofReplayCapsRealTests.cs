using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// The caps on the whole tree on a node of the build server, on Linux, Windows and macOS, as each holds
/// them (a scope's memory, or a sampled kill of the tree inside the sandbox or of the process group
/// without it; a Job Object's commit; the process group's sampled kill): a
/// memory cap and a wall cap far below what a kit needs end each verification with <c>memory_cap</c> or
/// <c>timeout</c>, never a rejection, and no process of its tree is left behind.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofReplayRealNode.CATEGORY)]
[Category(ProofReplayRealNode.CAPS)]
[NonParallelizable]
public sealed class ProofReplayCapsRealTests
{
    #region Constants

    private const string NAME = "pfr";

    /// <summary>Far below what the comparator or nanoda holds for a kit: they hold half a gigabyte and more.</summary>
    private const long SMALL_MEMORY = 192L << 20;

    /// <summary>Far below what either takes on a kit: they take tens of seconds.</summary>
    private const long SHORT_WALL = 4;

    #endregion

    #region Fields

    private ProofReplayRealNode m_node = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        m_node = ProofReplayRealNode.Require();
        await m_node.SetupAsync();
    }

    #endregion

    #region Cap Tests

    [TestCase(ProofResultWords.COMPARE)]
    [TestCase(ProofResultWords.KERNEL)]
    public async Task AMemoryCapFarBelowTheNeedEndsTheWholeTreeTest(string verification)
    {
        var caps = new ProofCapsData { MemoryBytes = SMALL_MEMORY, WallSeconds = 900 };

        var result = await RunAsync(verification, caps, "memory");

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.MEMORY_CAP, ProofResultWords.UNDETERMINED)), result.Ending?.Message);
            Assert.That(result.Ending, Is.Null, "a cap of ours is no ending of the program's");
            Assert.That(result.Seconds, Is.LessThan(caps.WallSeconds));
            Assert.That(result.Caps!.MemoryBytes, Is.EqualTo(SMALL_MEMORY));
            Assert.That(m_node.Running(), Is.Empty, "no process of the tree is left behind");
        });
    }

    [TestCase(ProofResultWords.COMPARE)]
    [TestCase(ProofResultWords.KERNEL)]
    public async Task AWallCapFarBelowTheNeedEndsTheWholeTreeTest(string verification)
    {
        // Within the wall cap a kit's tree holds under half a gigabyte: a memory cap a small runner can admit now.
        var caps = new ProofCapsData { MemoryBytes = 2L << 30, WallSeconds = SHORT_WALL };

        var result = await RunAsync(verification, caps, "wall");

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.TIMEOUT, ProofResultWords.UNDETERMINED)), result.Ending?.Message);
            Assert.That(result.Ending, Is.Null);
            Assert.That(result.Seconds, Is.InRange(SHORT_WALL, SHORT_WALL + 30));
            Assert.That(m_node.Running(), Is.Empty, "no process of the tree is left behind");
        });
    }

    #endregion

    #region Tools

    private async Task<ProofVerificationResultData> RunAsync(string verification, ProofCapsData caps, string label)
    {
        var package = await m_node.PackageAsync(verification, m_node.Kit(NAME, "solution"), m_node.Kit(NAME, "challenge"), ProofReplayPins.PFR, caps: caps);
        var result = await m_node.RunAsync($"kit={NAME} copy=capped-{label}", package);
        Assert.That(result.FaultCode, Is.Empty, result.FaultMessage);
        return result;
    }

    #endregion
}
