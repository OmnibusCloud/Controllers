using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// <c>Proof.ChallengeExport</c> given a replay's package, on a node whose Lean stands in: the challenge's modules
/// elaborated on the revision's profile and exported, the export packed and sent; a package of another revision that
/// names no profile is refused, as is one that breaks a rule, before any program runs; two nodes given one challenge
/// send the same export.
/// </summary>
[TestFixture]
public sealed class ProofChallengeTaskReplayTests
{
    #region Constants

    private const string TEXT = "import Mathlib\n\ntheorem sum_true : True := sorry\n";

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

    #region Task Tests

    [Test]
    public async Task AChallengeOfTheCheckProfilesRevisionIsExportedTest()
    {
        var package = Package();

        var answer = await RunAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That((answer.FaultCode, answer.Execution, answer.Refusal), Is.EqualTo(("", ProofResultWords.COMPLETED, "")), answer.FaultMessage);
            Assert.That(answer.Ticket, Is.EqualTo(package.Ticket));
            Assert.That(answer.Export, Is.Not.Null, "the export, packed and sent");
            Assert.That(answer.Precheck?.IsAccepted, Is.True);
            Assert.That(m_rig.Lean.ReplayChallenges.Single().Modules.Select(module => module.Name), Is.EqualTo(new[] { "Sample.Challenge" }));
        });
    }

    [Test]
    public async Task TheAnswerNamesEveryBlobTheNodeMadeTest()
    {
        var answer = await RunAsync(Package());

        Assert.Multiple(() =>
        {
            Assert.That(m_rig.Blobs.Ids, Is.Not.Empty);
            Assert.That(ProofTestBlobWalk.Find(answer), Is.EquivalentTo(m_rig.Blobs.Ids));
            Assert.That(m_rig.Blobs.Asked, Is.Empty, "the challenge's texts travel in the package");
        });
    }

    [Test]
    public async Task TwoNodesGivenOneChallengeSendTheSameExportTest()
    {
        var first = await RunAsync(Package());
        var second = await RunAsync(Package());

        Assert.That((second.Export?.Sha256, second.Export?.Bytes), Is.EqualTo((first.Export?.Sha256, first.Export?.Bytes)));
    }

    [Test]
    public async Task AnotherRevisionWithoutItsProfileIsRefusedTest()
    {
        var package = Package();
        package.Mathlib = "d88814353fcbcc0461c55b2a4585d3f44d903df1";

        var answer = await RunAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(answer.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(m_rig.Lean.ReplayChallenges, Is.Empty, "no program ran");
        });
    }

    [Test]
    public async Task APackageThatBreaksARuleRunsNothingTest()
    {
        var package = Package();
        package.Modules[0].Text += "\naxiom cheat : False\n";

        var answer = await RunAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(answer.FaultCode, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH), "the text is no longer the one the package names");
            Assert.That(m_rig.Lean.ReplayChallenges, Is.Empty, "no program ran");
        });
    }

    #endregion

    #region Tools

    private async Task<ProofChallengeExportData> RunAsync(ProofChallengePackageData package)
    {
        var folder = m_rig.In("challenge-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        return await new ProofChallengeTaskReplay(m_rig.Node, m_rig.Blobs, m_rig.Logger).RunAsync(package, folder, null, CancellationToken.None);
    }

    private static ProofChallengePackageData Package()
    {
        return new ProofChallengePackageData
        {
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Lean = ProofProfilePins.LEAN_VERSION,
            LeanGithash = ProofProfilePins.LEAN_GITHASH,
            Mathlib = ProofProfilePins.MATHLIB_COMMIT,
            Modules = [new ProofChallengeModuleData { Name = "Sample.Challenge", Text = TEXT, Sha256 = ProofChallengeModules.Digest(TEXT) }],
            Theorems = ["sum_true"],
            PermittedAxioms = [.. ProofAxioms.STANDARD]
        };
    }

    #endregion
}
