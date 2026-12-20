using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// What a package of the compiled form asks of a machine before it is worked on, and what it says when a machine cannot:
/// the disk is asked for before anything is fetched, and a batch that did not complete names the module that did not.
/// </summary>
[TestFixture]
public sealed class ProofCompiledTaskTests
{
    #region Constants

    private const long ARCHIVE = 1L << 30;

    #endregion

    #region Fields

    private ProofNodeRig m_rig = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_rig = new ProofNodeRig();
    }

    [TearDown]
    public void TearDown()
    {
        m_rig.Dispose();
    }

    #endregion

    #region Disk Tests

    [Test]
    public async Task TheDiskIsAskedForBeforeAnythingIsFetchedTest()
    {
        m_rig.Free = 4 * ARCHIVE - 1;

        var replayed = await new ProofCompiledTaskReplay(m_rig.Node, m_rig.Blobs, m_rig.Logger).RunAsync(Package(ProofResultWords.FAST), m_rig.In("job"), null, CancellationToken.None);
        var exported = await new ProofCompiledTaskExport(m_rig.Node, m_rig.Blobs, m_rig.Logger).RunAsync(Package(ProofResultWords.EXPORT_COMPILED), m_rig.In("job"), null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That((replayed.FaultCode, replayed.FaultMessage), Is.EqualTo((ProofResultWords.DISK_INSUFFICIENT, ProofNodeFaults.DISK)));
            Assert.That(exported.FaultCode, Is.EqualTo(ProofResultWords.DISK_INSUFFICIENT));
            Assert.That(m_rig.Blobs.Downloads, Is.Zero, "an archive of a gigabyte is not fetched in vain");
        });
    }

    #endregion

    #region Batch Tests

    // The executions of a batch's modules, and what the batch says: the first that did not complete, by its place in the manifest.
    [TestCase("completed completed", ProofResultWords.COMPLETED, "")]
    [TestCase("completed crashed", ProofResultWords.CRASHED, "Sample.M5: crashed: said 5")]
    [TestCase("crashed timeout", ProofResultWords.TIMEOUT, "Sample.M4: crashed: said 4")]
    public void ABatchNamesItsFirstModuleThatDidNotCompleteTest(string executions, string execution, string message)
    {
        var rows = executions.Split(' ').Select((word, place) => new ProofModuleRowData
        {
            Index = 4 + place, Module = $"Sample.M{4 + place}", Execution = word, Outcome = word == ProofResultWords.COMPLETED ? ProofResultWords.ACCEPTED : ProofResultWords.UNDETERMINED,
            Message = word == ProofResultWords.COMPLETED ? "" : $"said {4 + place}"
        }).ToList();

        var answer = ProofCompiledTaskReplay.Aggregate(Package(ProofResultWords.FAST), [], rows);

        Assert.That((answer.Execution, answer.Message), Is.EqualTo((execution, message)));
    }

    #endregion

    #region Tools

    private static ProofCompiledPackageData Package(string verification)
    {
        var digest = new string('a', 64);
        var isExport = verification == ProofResultWords.EXPORT_COMPILED;
        return new ProofCompiledPackageData
        {
            Verification = verification, Ticket = ProofTickets.New(), RequiredControllerVersion = ControllerBuildInfo.VERSION, Lean = ProofProfilePins.LEAN_VERSION, LeanGithash = ProofProfilePins.LEAN_GITHASH,
            Mathlib = ProofProfilePins.MATHLIB_COMMIT, ArchiveBlobId = Guid.NewGuid(), ArchiveSha256 = digest, ArchiveBytes = ARCHIVE, ModulesBlobId = Guid.NewGuid(), ModulesSha256 = digest, ModulesBytes = 100,
            ModuleCount = 1, SolutionModule = "Sample", Theorems = ["main"], PermittedAxioms = [.. ProofAxioms.STANDARD], Batch = isExport ? [] : [0],
            Challenge = isExport ? new ProofExportBlobData { BlobId = Guid.NewGuid(), BlobSha256 = digest, BlobBytes = 100, Sha256 = digest, Bytes = 1_000 } : null
        };
    }

    #endregion
}
