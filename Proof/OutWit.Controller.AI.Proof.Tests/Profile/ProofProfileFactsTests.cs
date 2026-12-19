using System.Text.Json;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The facts for the diagnostics: what the store holds whole, the machine's figures and the degree, in
/// the published type, without a folder or a name of the machine.
/// </summary>
[TestFixture]
public sealed class ProofProfileFactsTests
{
    #region Fields

    private ProofProfileFolder m_folder = null!;
    private ProofProfileStore m_store = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store")));
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public void AnEmptyStoreHoldsNothingTest()
    {
        var facts = ProofProfileFacts.Read(m_store, Machine());

        Assert.Multiple(() =>
        {
            Assert.That(facts.ToolchainsHeld, Is.Empty);
            Assert.That(facts.ProfilesHeld, Is.Empty);
            Assert.That(facts.FreeDiskBytes, Is.GreaterThan(0), "of the volume the store would be on");
            Assert.That(Directory.Exists(m_folder.In("store")), Is.False, "looking makes nothing");
        });
    }

    [Test]
    public async Task WhatIsHeldWholeIsNamedByItsVersionAndItsIdTest()
    {
        var sample = new ProofProfileSample(1, 4096);
        using var server = new ProofProfileServer();
        using var fetcher = new ProofProfileFetcher();
        var set = sample.Served(server);
        using (var answer = await new ProofProfilePreparation(set, m_store, fetcher, new ProofProfileToolsFake(sample), _ => -1).RunAsync(null, CancellationToken.None))
        {
            Assert.That(answer.IsReady, Is.True, answer.Reason);
            var facts = ProofProfileFacts.Read(m_store, Machine());

            Assert.Multiple(() =>
            {
                Assert.That(facts.ToolchainsHeld, Is.EqualTo(new[] { set.Toolchain.Version }));
                Assert.That(facts.ProfilesHeld, Is.EqualTo(new[] { set.Library.Id }));
                Assert.That(facts.Platform, Is.EqualTo(ProofProfilePlatforms.Current));
                Assert.That(facts.ControllerVersion, Is.EqualTo(ControllerBuildInfo.VERSION));
            });

            File.Delete(Path.Combine(answer.Setup!.SearchPath[0], "Mathlib", "M1.olean"));
        }

        Assert.That(ProofProfileFacts.Read(m_store, Machine()).ProfilesHeld, Is.Empty, "not whole any more");
    }

    [Test]
    public void TheFiguresAreTheMachinesAndTheDegreeIsTheirsTest()
    {
        var machine = Machine();

        var facts = ProofProfileFacts.Read(m_store, machine);

        Assert.Multiple(() =>
        {
            Assert.That(facts.MemoryBytes, Is.EqualTo(machine.TotalMemory));
            Assert.That(facts.AvailableMemoryBytes, Is.EqualTo(machine.AvailableMemory));
            Assert.That(facts.CommitLimitBytes, Is.EqualTo(machine.CommitLimit));
            Assert.That(facts.CommitChargedBytes, Is.EqualTo(machine.CommitCharge));
            Assert.That(facts.CheckDegree, Is.EqualTo(ProofDegree.Of(machine).Degree).And.GreaterThan(0));
            Assert.That(facts.DegreeReason, Is.EqualTo(ProofResultWords.CORES));
        });
    }

    [Test]
    public void EveryReasonHasItsWordOfTheDocumentsTest()
    {
        var machine = Machine();
        var blind = Machine(total: 0);

        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileFacts.Word(ProofDegreeLimit.Cores, machine), Is.EqualTo("cores"));
            Assert.That(ProofProfileFacts.Word(ProofDegreeLimit.Ceiling, machine), Is.EqualTo("cap"));
            Assert.That(ProofProfileFacts.Word(ProofDegreeLimit.Memory, machine), Is.EqualTo("memory"));
            Assert.That(ProofProfileFacts.Word(ProofDegreeLimit.Commit, machine), Is.EqualTo("commit"));
            Assert.That(ProofProfileFacts.Word(ProofDegreeLimit.Machine, machine), Is.EqualTo("memory"));
            Assert.That(ProofProfileFacts.Word(ProofDegreeLimit.Machine, blind), Is.EqualTo("no_memory"), "the system gave no figure");
            Assert.That(ProofProfileFacts.Read(m_store, blind).CheckDegree, Is.Zero);
        });
    }

    [Test]
    public void NothingOfTheMachineIsInThemTest()
    {
        var text = JsonSerializer.Serialize(ProofProfileFacts.Read(m_store, ProofDegreeMachine.Current()));

        Assert.That(text, Does.Not.Contain(Environment.MachineName).IgnoreCase.And.Not.Contain(JsonEncodedText.Encode(m_folder.Path).ToString()).And.Not.Contain(Environment.UserName).IgnoreCase);
    }

    #endregion

    #region Tools

    private static ProofDegreeMachine Machine(long total = 64L << 30)
    {
        return new ProofDegreeMachine { Platform = ProofDegreePlatform.Linux, Cores = 4, TotalMemory = total, AvailableMemory = total, CommitLimit = 7, CommitCharge = 5 };
    }

    #endregion
}
