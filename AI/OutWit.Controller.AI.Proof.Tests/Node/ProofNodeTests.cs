using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// What a node has of its machine: where the store lies on a host with a cache storage, with a temp storage
/// and with neither; the profile made ready ahead of a run, as much of it as the machine can use; and what the
/// node says of itself.
/// </summary>
[TestFixture]
public sealed class ProofNodeTests
{
    #region Root Tests

    [Test]
    public void AHostsCacheStorageIsTakenBeforeItsTempStorageTest()
    {
        using var folder = new ProofProfileFolder();
        var cache = new CacheStorage(folder.In("cache"));
        var services = new ProofTestServices((typeof(ICacheStorage), cache), (typeof(IWitTempStorage), new ProofTestTempStorage(folder.In("temp"))));

        var root = ProofProfileRootCache.Of(services, out var problem, typeof(ICacheStorage));

        Assert.Multiple(() =>
        {
            Assert.That(root!.Folder, Is.EqualTo(folder.In("cache", ControllerBuildInfo.NAME)));
            Assert.That(problem, Is.Empty);
            Assert.That(cache.Asked, Is.EqualTo(new[] { ControllerBuildInfo.NAME }));
        });
    }

    [Test]
    public void AHostWithoutACacheStorageHasNoneTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileRootCache.Of(new ProofTestServices(), out var problem), Is.Null, "the engine does not know the type, or the host does not have the service");
            Assert.That(problem, Is.Empty);
            Assert.That(ProofProfileRootCache.Of(new ProofTestServices(), out problem, typeof(ICacheStorage)), Is.Null);
            Assert.That(problem, Is.Empty);
            Assert.That(ProofProfileRootCache.Of(new ProofTestServices((typeof(string), "another type")), out problem, typeof(string)), Is.Null, "a type without the method");
            Assert.That(problem, Is.Empty);
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("a/relative/folder")]
    public void ACacheStorageThatGivesNoFolderIsSaidAndNotUsedTest(string? given)
    {
        Assert.That(ProofProfileRootCache.Of(new ProofTestServices((typeof(ICacheStorage), new CacheStorage(given))), out var problem, typeof(ICacheStorage)), Is.Null);
        Assert.That(problem, Is.Not.Empty);
    }

    [Test]
    public void ACacheStorageThatThrowsIsSaidByItsKindAloneTest()
    {
        var services = new ProofTestServices((typeof(ICacheStorage), new CacheStorage("x") { Failure = new IOException("no room at /srv/people") }));

        Assert.That(ProofProfileRootCache.Of(services, out var problem, typeof(ICacheStorage)), Is.Null);
        Assert.That(problem, Is.EqualTo(nameof(IOException)));
    }

    [Test]
    public void TheTempStorageIsTheStoresPlaceOtherwiseAndOneHostHasOneNodeTest()
    {
        using var folder = new ProofProfileFolder();
        var services = new ProofTestServices((typeof(IWitTempStorage), new ProofTestTempStorage(folder.In("temp"))));
        var log = new ProofTestLogger();

        var node = ProofNode.Of(services, log);

        Assert.Multiple(() =>
        {
            Assert.That(ProofNode.Of(services, log), Is.SameAs(node));
            Assert.That(new ProofProfileRootTemp(folder.In("temp")).Folder, Is.EqualTo(folder.In("temp", ProofProfileRootTemp.NAME)));
            Assert.That(ProofNode.Of(null, log), Is.Not.SameAs(node), "a host without any storage: the system's temporary folder");
            Assert.That(log.Lines, Is.Empty);
        });
    }

    #endregion

    #region Preparation Tests

    [Test]
    public async Task APreparationSaysWhatItMadeAndWhatItTookTest()
    {
        using var rig = new ProofNodeRig();
        var prepared = await PrepareAsync(rig, "");
        var again = await PrepareAsync(rig, ProofProfilePins.ID);

        Assert.Multiple(() =>
        {
            Assert.That(prepared.FaultCode, Is.Empty, prepared.FaultMessage);
            Assert.That(prepared.ProfileId, Is.EqualTo(ProofProfilePins.ID));
            Assert.That(prepared.Prepared, Is.EqualTo(ProofPreparationData.PROFILE));
            Assert.That(prepared.CheckDegree, Is.EqualTo(4));
            Assert.That(prepared.FetchedBytes, Is.GreaterThan(0));
            Assert.That(prepared.Steps.Select(step => $"{step.Part} {step.Stage}"), Is.SupersetOf(new[] { "toolchain fetch", "library fetch", "module build", "loop build", "which build" }));
            Assert.That(again.Prepared, Is.EqualTo(ProofPreparationData.PROFILE));
            Assert.That(again.FetchedBytes, Is.Zero);
            Assert.That(again.Steps.Select(step => step.Stage), Has.None.EqualTo("fetch"));
        });
    }

    [Test]
    public async Task AMachineTooSmallForTheProfileGetsTheToolchainAloneTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));
        var prepared = await PrepareAsync(rig, "");

        Assert.Multiple(() =>
        {
            Assert.That(prepared.Prepared, Is.EqualTo(ProofPreparationData.TOOLCHAIN));
            Assert.That(prepared.CheckDegree, Is.Zero);
            Assert.That(prepared.DegreeReason, Is.Not.Empty);
            Assert.That(rig.Server.Requests, Has.All.Contains("toolchain"));
        });
    }

    [Test]
    public async Task AMachineTooSmallForAComparatorGetsNothingTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 2, available: 1));
        var prepared = await PrepareAsync(rig, "");

        Assert.Multiple(() =>
        {
            Assert.That(prepared.Prepared, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(prepared.FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(rig.Server.Requests, Is.Empty);
        });
    }

    [Test]
    public async Task AMachineThatIsMerelyFullNowGetsEverythingTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 64, available: 2));
        var prepared = await PrepareAsync(rig, "");

        Assert.Multiple(() =>
        {
            Assert.That(prepared.CheckDegree, Is.Zero);
            Assert.That(prepared.Prepared, Is.EqualTo(ProofPreparationData.PROFILE));
        });
    }

    [Test]
    public async Task AnotherProfileAndAFailureAreSaidWithTheirCodesTest()
    {
        using var rig = new ProofNodeRig();
        var other = await PrepareAsync(rig, "lean-4.0.0-mathlib-00000000");
        var requests = rig.Server.Requests.Count;
        rig.Tools.Before = (name, _) => name == "BuildLoop" ? "it said " + rig.Root : null;
        var failed = await PrepareAsync(rig, "");

        Assert.Multiple(() =>
        {
            Assert.That(other.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(requests, Is.Zero);
            Assert.That(failed.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(failed.Prepared, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(failed.FetchedBytes, Is.GreaterThan(0), "what it took is said all the same");
        });
        ProofNodeLeaks.AssertNone(rig.Root, [other.ToString(), other.FaultMessage, failed.ToString(), failed.FaultMessage]);
    }

    [Test]
    public async Task TheAnswerIsAValueTest()
    {
        using var rig = new ProofNodeRig();
        var prepared = await PrepareAsync(rig, "");
        var copy = prepared.Clone();
        copy.Steps[0].Bytes++;

        Assert.Multiple(() =>
        {
            Assert.That(prepared.Clone().Is(prepared), Is.True);
            Assert.That(copy.Is(prepared), Is.False);
            Assert.That(MemoryPack.MemoryPackSerializer.Deserialize<ProofPreparationData>(MemoryPack.MemoryPackSerializer.Serialize(prepared))!.Is(prepared), Is.True);
        });
    }

    #endregion

    #region Diagnostics Tests

    [Test]
    public async Task TheDiagnosticsSayWhatIsHeldAndWhyThereIsNoSandboxTest()
    {
        using var rig = new ProofNodeRig();
        var before = rig.Node.Diagnostics();
        await PrepareAsync(rig, "");
        var diagnostics = rig.Node.Diagnostics();

        Assert.Multiple(() =>
        {
            Assert.That(diagnostics.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(before.SandboxProblem, Is.EqualTo(ProofNodeRig.MEANS.Problem()), "why there is no sandbox, and how the caps hold");
            Assert.That(diagnostics.SandboxProblem, Is.EqualTo(ProofNodeRig.MEANS.Problem() + "; " + ProofNode.NO_NANODA), "the sample's toolchain has no second kernel");
            Assert.That(diagnostics.ControllerVersion, Is.EqualTo(ControllerBuildInfo.VERSION));
            Assert.That(before.ToolchainsHeld.Concat(before.ProfilesHeld), Is.Empty);
            Assert.That(diagnostics.ToolchainsHeld, Has.Count.EqualTo(1));
            Assert.That(diagnostics.ProfilesHeld, Has.Count.EqualTo(1));
            Assert.That(diagnostics.CheckDegree, Is.EqualTo(4));
            Assert.That(diagnostics.MemoryBytes, Is.EqualTo(ProofDegreeFake.Bytes(64)));
            Assert.That(rig.Server.Requests, Has.Count.EqualTo(2), "to say it, nothing is fetched");
        });
        ProofNodeLeaks.AssertNone(rig.Root, [before.ToString(), diagnostics.ToString(), System.Text.Json.JsonSerializer.Serialize(diagnostics)]);
    }

    #endregion

    #region Tools

    private static async Task<ProofPreparationData> PrepareAsync(ProofNodeRig rig, string profile)
    {
        return await ProofNodePreparation.RunAsync(rig.Node, profile, null, rig.Logger, CancellationToken.None);
    }

    /// <summary>The engine's interface as a newer host has it: the method alone.</summary>
    private interface ICacheStorage
    {
        string? GetFolder(string controllerName);
    }

    private sealed class CacheStorage(string? folder) : ICacheStorage
    {
        public string? GetFolder(string controllerName)
        {
            Asked.Add(controllerName);
            if (Failure != null)
                throw Failure;

            return string.IsNullOrEmpty(folder) ? folder : Path.Combine(folder, controllerName);
        }

        public Exception? Failure { get; init; }

        public List<string> Asked { get; } = [];
    }

    #endregion
}
