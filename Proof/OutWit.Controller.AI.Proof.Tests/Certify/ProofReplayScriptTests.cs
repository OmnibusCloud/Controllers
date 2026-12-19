using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Certify.Real;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The replay's scripts as the controller ships them, read from their files by the engine's own loader: the preflight
/// that asks no machine says what a submission comes to; <c>ProofReplay</c> is a job the engine's local host takes, within
/// its bounds of activities and variables; and the bound of a local job's time, which a whole replay with Lean outlasts,
/// can be taken away by the tests that run one.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofReplayScriptTests
{
    #region Constants

    private const string PREFLIGHT = "ProofReplayPreflight";
    private const string REPLAY = "ProofReplay";

    #endregion

    #region Fields

    private ProofNodeRig m_node = null!;
    private ProofEngineRig m_engine = null!;
    private string m_root = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_node = new ProofNodeRig();
        ProofNode.Give(m_node.Settings);
        m_root = Path.Combine(Path.GetTempPath(), "proof-replay-script-" + Guid.NewGuid().ToString("N"));
        m_engine = new ProofEngineRig(m_root, 2);
    }

    [TearDown]
    public void TearDown()
    {
        m_engine.Dispose();
        m_node.Dispose();
        try
        {
            Directory.Delete(m_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region Script Tests

    [TestCase(false, true)]
    [TestCase(true, false)]
    public async Task ThePreflightScriptSaysWhatASubmissionComesToTest(bool allowNative, bool runnable)
    {
        var (manifest, challenge, project) = ProofReplayDrive.Submission(ProofRunWords.COMPILED);
        var blobs = m_engine.Blobs;

        var (status, variables) = await m_engine.ScriptAsync(PREFLIGHT, await blobs.UploadBytesAsync(manifest, "manifest.json"), await blobs.UploadBytesAsync(challenge, "challenge.json"),
            await blobs.UploadBytesAsync(project, "project.bin"), new ProofReplayOptionsData { AllowNative = allowNative });

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        var data = (ProofReplayPreflightData)variables["result"].Value!;
        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.Form, Is.EqualTo(ProofForm.Compiled));
        });
    }

    [Test]
    public void TheReplayScriptIsAJobTheLocalHostTakesTest()
    {
        var job = m_engine.Engine.Compile(m_engine.ScriptOf(REPLAY));

        Assert.Multiple(() =>
        {
            Assert.That(job.Activities, Has.Count.LessThanOrEqualTo(50), "the local host's bound of activities");
            Assert.That(() => m_engine.Engine.ScheduleProcessing(job), Throws.Nothing, "the local host takes it within its bounds");
        });
    }

    [Test]
    public void EveryStepGoesToTwoMachinesAndOnceMoreToThreeTest()
    {
        var script = m_engine.ScriptOf(REPLAY);
        var fanOuts = script.Split('\n').Select(line => line.Trim()).Where(line => line.Contains("Grid.ForEach(", StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain($"Grid.Replicas({ProofReplayStep.FIRST_COPIES})").And.Contain($"Grid.Replicas({ProofReplayStep.AGAIN_COPIES})"));
            Assert.That(fanOuts, Has.Count.EqualTo(2 * ProofReplayStep.ALL.Count), "a fan-out of each step's first round and one of the round sent again");
            Assert.That(fanOuts.Where((_, place) => place % 2 == 0), Has.All.Contain(", two)"), "a step's first round on two machines");
            Assert.That(fanOuts.Where((_, place) => place % 2 == 1), Has.All.Contain(", three)"), "what goes once more, on three");
        });
    }

    [Test]
    public void TheBoundOfALocalJobsTimeCanBeTakenAwayTest()
    {
        Assert.That(ProofEngineTimeLimit.Timers(m_engine.Engine), Is.Not.Null, "the SDK's table of the jobs' timers, found by its kind");
    }

    #endregion
}
