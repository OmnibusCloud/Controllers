using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// What a node says when a folder of its own is too deep for the toolchain's programs: the code that was, with the
/// sentence that names the cause; the figures in its own log alone; and nothing of it is a word about the project.
/// </summary>
[TestFixture]
public sealed class ProofNodeDepthTests
{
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

    #region Sentence Tests

    [TestCase(nameof(ProofProfileUse.Check), ProofResultWords.PROFILE_UNAVAILABLE)]
    [TestCase(nameof(ProofProfileUse.Compiled), ProofResultWords.PROFILE_UNAVAILABLE)]
    [TestCase(nameof(ProofProfileUse.Make), ProofResultWords.PROFILE_UNAVAILABLE)]
    [TestCase(nameof(ProofProfileUse.Confirm), ProofResultWords.TOOLCHAIN_UNAVAILABLE)]
    public void AStoreTooDeepIsToldInItsFaultTest(string use, string code)
    {
        using var answer = new ProofProfileAnswer([]) { Fault = ProofProfileFault.PathTooLong, Reason = "the figures", Report = new ProofProfileReport() };

        var fault = ProofNodeFaults.Of(answer, Enum.Parse<ProofProfileUse>(use));

        Assert.That((fault.Code, fault.Message), Is.EqualTo((code, ProofNodeFaults.DEEP)));
    }

    #endregion

    #region Job Tests

    [Test]
    [Platform("Win")]
    public async Task AProjectWhoseFilesAreTooDeepForTheMachineIsNotRefusedTest()
    {
        // As long as a module's name may be below the job's folder, and one longer.
        var folder = m_rig.In("job");
        var room = ProofProfileDepth.LONGEST - Path.Combine(folder, "files").Length - 1 - ".olean".Length;

        var (fits, _) = await ReplayAsync(new string('M', room), folder);
        var (deep, lines) = await ReplayAsync(new string('M', room + 1), folder);

        Assert.Multiple(() =>
        {
            Assert.That(fits.FaultCode, Is.Not.EqualTo(ProofResultWords.PACKAGE_UNREADABLE), "its files are looked at");
            Assert.That((deep.FaultCode, deep.FaultMessage, deep.Refusal), Is.EqualTo((ProofResultWords.PACKAGE_UNREADABLE, ProofNodeFaults.DEEP_JOB, "")), "the machine's fault, and no refusal of the project");
            Assert.That(lines, Does.Contain($"the longest path in it would have {ProofProfileDepth.LONGEST + 1}"));
        });
    }

    [Test]
    [Platform("Win")]
    public async Task AProfileIsNotMadeInAFolderTooDeepForGitTest()
    {
        var request = new ProofProfileRequestData
        {
            Ticket = ProofTickets.New(), RequiredControllerVersion = ControllerBuildInfo.VERSION, Lean = "4.36.0-rc1", LeanGithash = new string('a', 40), Mathlib = new string('b', 40)
        };
        var folder = m_rig.In(new string('d', ProofProfileDepth.LONGEST - ProofProfileMathlib.LONGEST));

        var made = await new ProofProfileMakeTask(m_rig.Node, m_rig.Blobs, m_rig.Logger, "http://127.0.0.1:9/never asked").RunAsync(request, folder, null, CancellationToken.None);

        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.DEEP_JOB)));
    }

    #endregion

    #region Tools

    /// <summary>A package of one module, replayed in a folder as the activity does; its archive is no zip, which is looked at after the names.</summary>
    private async Task<(ProofReplayModulesData Answer, string Lines)> ReplayAsync(string module, string folder)
    {
        Directory.CreateDirectory(folder);
        var digest = new string('0', 64);
        var modules = m_rig.In("modules.bin");
        ProofPackageWriter.Write(modules, ProofPackageKind.Modules, (IReadOnlyList<ProofReplayManifestModuleData>)[new ProofReplayManifestModuleData { Module = module, Olean = digest }]);
        var archive = m_rig.In("archive.zip");
        await File.WriteAllTextAsync(archive, "no zip");
        var package = new ProofCompiledPackageData
        {
            Verification = ProofResultWords.FAST, Ticket = ProofTickets.New(), RequiredControllerVersion = ControllerBuildInfo.VERSION, Lean = ProofProfilePins.LEAN_VERSION,
            LeanGithash = ProofProfilePins.LEAN_GITHASH, Mathlib = ProofProfilePins.MATHLIB_COMMIT, ArchiveBlobId = await m_rig.Blobs.UploadFileAsync(archive),
            ArchiveSha256 = ProofPackageCodec.HashFile(archive), ArchiveBytes = new FileInfo(archive).Length, ModulesBlobId = await m_rig.Blobs.UploadFileAsync(modules),
            ModulesSha256 = ProofPackageCodec.HashFile(modules), ModulesBytes = new FileInfo(modules).Length, ModuleCount = 1, SolutionModule = module, Theorems = ["main"],
            PermittedAxioms = [.. ProofAxioms.STANDARD], Batch = [0]
        };

        var answer = await new ProofCompiledTaskReplay(m_rig.Node, m_rig.Blobs, m_rig.Logger).RunAsync(package, folder, null, CancellationToken.None);
        return (answer, m_rig.Log.Text);
    }

    #endregion
}
