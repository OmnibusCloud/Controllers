using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// What a store keeps of replay profiles beside the <c>check</c> profile: two of each kind of their parts, those used
/// last; one a job holds is never removed whatever its age; and when a preparation needs disk, the replay parts nobody
/// holds go first, the one used the longest ago first, and nothing else.
/// </summary>
[TestFixture]
public sealed class ProofProfileKeepingTests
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

    #region Sweep Tests

    [Test]
    public async Task AThirdReplayProfileLetsTheOneUsedLongestAgoGoTest()
    {
        var first = await InstallAsync("a", ProofProfilePartKind.Cache, 3);
        var second = await InstallAsync("b", ProofProfilePartKind.Cache, 2);
        var third = await InstallAsync("c", ProofProfilePartKind.Cache, 1);

        var removed = m_store.Sweep([]);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.EqualTo(new[] { Path.GetFileName(first.Folder) }));
            Assert.That(Directory.Exists(second.Folder) && Directory.Exists(third.Folder), Is.True, "the two used last stay");
        });
    }

    [Test]
    public async Task TwoReplayProfilesAreKeptWholeTest()
    {
        await InstallAsync("a", ProofProfilePartKind.Release, 4);
        await InstallAsync("b", ProofProfilePartKind.Release, 3);
        await InstallAsync("c", ProofProfilePartKind.Cache, 2);
        await InstallAsync("d", ProofProfilePartKind.Cache, 1);

        Assert.That(m_store.Sweep([]), Is.Empty, "two of each kind of their parts");
    }

    [Test]
    public async Task APartAPreparationHoldsCountsAmongTheKeptTest()
    {
        var oldest = await InstallAsync("a", ProofProfilePartKind.Cache, 3);
        var middle = await InstallAsync("b", ProofProfilePartKind.Cache, 2);
        var newest = await InstallAsync("c", ProofProfilePartKind.Cache, 1);

        var removed = m_store.Sweep([oldest]);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.EqualTo(new[] { Path.GetFileName(middle.Folder) }), "the held one and the one used last stay");
            Assert.That(Directory.Exists(oldest.Folder) && Directory.Exists(newest.Folder), Is.True);
        });
    }

    [Test]
    public async Task AReplayPartAJobHoldsIsNotRemovedWhateverItsAgeTest()
    {
        var oldest = await InstallAsync("a", ProofProfilePartKind.Cache, 3);
        await InstallAsync("b", ProofProfilePartKind.Cache, 2);
        await InstallAsync("c", ProofProfilePartKind.Cache, 1);

        using (m_store.Use(oldest))
        {
            Age(oldest, 3);
            Assert.That(m_store.Sweep([]), Is.Empty, "a job holds it");
        }

        Assert.That(m_store.Sweep([]), Is.EqualTo(new[] { Path.GetFileName(oldest.Folder) }), "once nobody holds it");
    }

    #endregion

    #region Room Tests

    [Test]
    public async Task RoomIsMadeByTheReplayPartsUsedLongestAgoAndNoMoreTest()
    {
        var toolchain = await InstallAsync("t", ProofProfilePartKind.Toolchain, 9);
        var first = await InstallAsync("a", ProofProfilePartKind.Release, 3);
        var second = await InstallAsync("b", ProofProfilePartKind.Cache, 2);
        await InstallAsync("c", ProofProfilePartKind.Cache, 1);

        var removed = ProofProfileKeeping.MakeRoom(m_store, [], 100, () => m_store.Parts().Count <= 2 ? 100 : 10);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.EqualTo(new[] { Path.GetFileName(first.Folder), Path.GetFileName(second.Folder) }));
            Assert.That(Directory.Exists(toolchain.Folder), Is.True, "the check profile's parts are never made room with");
        });
    }

    [Test]
    public async Task RoomIsNotMadeWithWhatAPreparationHoldsTest()
    {
        var first = await InstallAsync("a", ProofProfilePartKind.Cache, 3);
        var second = await InstallAsync("b", ProofProfilePartKind.Cache, 2);

        var removed = ProofProfileKeeping.MakeRoom(m_store, [first.Folder], 100, () => 10);

        Assert.Multiple(() =>
        {
            Assert.That(removed, Is.EqualTo(new[] { Path.GetFileName(second.Folder) }));
            Assert.That(Directory.Exists(first.Folder), Is.True);
        });
    }

    [TestCase(100L)]
    [TestCase(-1L)]
    public async Task NothingIsRemovedWhenTheDiskIsEnoughOrUnknownTest(long free)
    {
        await InstallAsync("a", ProofProfilePartKind.Cache, 2);

        Assert.That(ProofProfileKeeping.MakeRoom(m_store, [], 100, () => free), Is.Empty);
    }

    #endregion

    #region Tools

    /// <summary>A part installed and used a number of hours ago.</summary>
    private async Task<ProofProfileHeld> InstallAsync(string name, ProofProfilePartKind kind, int hoursAgo)
    {
        Directory.CreateDirectory(m_folder.In("store", "parts"));
        Directory.CreateDirectory(m_folder.In("store", "use"));
        var part = new ProofProfilePartFake(name, kind);
        var staged = m_store.Stage();
        var list = await part.MakeAsync(staged);
        var held = await m_store.InstallAsync(part, staged, list, CancellationToken.None);
        m_store.Use(held).Dispose();
        Age(held, hoursAgo);
        return held;
    }

    private void Age(ProofProfileHeld held, int hoursAgo)
    {
        File.SetLastWriteTimeUtc(m_folder.In("store", "use", Path.GetFileName(held.Folder)), DateTime.UtcNow.AddHours(-hoursAgo));
    }

    #endregion
}
