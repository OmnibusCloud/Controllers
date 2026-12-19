using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// How deep a store may be on Windows, where the toolchain's programs open no path past
/// <see cref="ProofProfileDepth.LONGEST"/>: the depth of a client's folder for a user's name, for every part of both
/// kinds of profile; a revision whose names are longer than those measured, which is refused by its own names before any
/// file is unpacked, or before it is put into its place; and a store that is no deeper than they need, which is not.
/// </summary>
[TestFixture]
public sealed class ProofProfileDepthTests
{
    #region Constants

    /// <summary>The longest name of a user's folder a client's store fits below, as the workflow's jobs prove it with Lean's programs.</summary>
    private const int LONGEST_NAME = 32;

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;
    private ProofProfileToolsFake m_tools = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_tools = new ProofProfileToolsFake(new ProofProfileSample(filler: 16));
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Client Tests

    [TestCase(5, 71)]
    [TestCase(7, 73)]
    [TestCase(20, 86)]
    [TestCase(LONGEST_NAME, 98)]
    [Platform("Win")]
    public void EveryPartFitsWhereAClientKeepsTheStoreTest(int name, int folder)
    {
        var store = Client(name);

        Assert.Multiple(() =>
        {
            Assert.That(store.Folder, Has.Length.EqualTo(folder));
            foreach (var part in Parts())
                Assert.That(() => store.EnsureDepth(store.LongestPath(part)), Throws.Nothing, part.Kind.ToString());
        });
    }

    [Test]
    [Platform("Win")]
    public void AUsersNameOneLongerDoesNotFitAndIsToldWithoutAPathTest()
    {
        var store = Client(LONGEST_NAME + 1);

        var failure = Assert.Throws<ProofProfileException>(() => store.EnsureDepth(Parts().Max(store.LongestPath)))!;

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.PathTooLong));
            Assert.That(failure.Message, Is.EqualTo("the store's folder is too deep: its own path has 99 characters, the longest path in it would have 256, and Lean's programs take none past 255 on Windows"));
        });
    }

    [Test]
    public void APathOfAnyLengthFitsWhereThereIsNoLimitTest()
    {
        Assert.That(ProofProfileDepth.Fits(ProofProfileDepth.LONGEST + 1), Is.EqualTo(!OperatingSystem.IsWindows()));
    }

    [Test]
    public void TheLongestPathIsTheOneWhereThePartIsMadeOrHeldTest()
    {
        var store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store")));
        var below = store.Folder.Length + 1;

        Assert.Multiple(() =>
        {
            Assert.That(store.LongestPath(ProofProfilePartKind.Cache, 125, 125) - below, Is.EqualTo("parts/rlib-01234567-2/files/".Length + 125), "as it is held");
            Assert.That(store.LongestPath(ProofProfilePartKind.Cache, 125, 150) - below, Is.EqualTo("staging/01234567/files/".Length + 150), "with what the unpacker writes beside it");
        });
    }

    #endregion

    #region Name Tests

    [TestCase(0)]
    [TestCase(1)]
    [Platform("Win")]
    public void ARevisionIsHeldToItsOwnNamesBeforeItIsUnpackedTest(int over)
    {
        // A module whose longest path, as it is made or held, is as long as the programs take, or one longer.
        var store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store")));
        var room = ProofProfileDepth.LONGEST - store.LongestPath(ProofProfilePartKind.Cache, 0, ProofProfilePacked.HASH.Length);
        const string FOLDER = ".lake/build/lib/lean/Mathlib/";
        var module = FOLDER + new string('m', room + over - FOLDER.Length - ".olean.private".Length);
        var making = Making(store);
        var packed = Path.Combine(making.Staged, ProofProfilePartCache.PACKED);
        Directory.CreateDirectory(packed);
        File.WriteAllBytes(Path.Combine(packed, "1.ltar"), ProofProfilePackedTests.Head("./" + module));
        m_tools.Before = (_, _) => "the stand-in was asked to unpack it";

        var failure = Assert.Throws<ProofProfileException>(() => ProofProfilePartCache.Unpack(Cache(), making, packed, ["1.ltar"], 1, CancellationToken.None))!;

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(over == 0 ? ProofProfileFault.Program : ProofProfileFault.PathTooLong), failure.Message);
            Assert.That(m_tools.Unpacks, Is.EqualTo(over == 0 ? 1 : 0), "a file too deep is never unpacked");
        });
    }

    [Test]
    [Platform("Win")]
    public async Task APartWhoseNamesAreTooLongInItsPlaceIsNotHeldTest()
    {
        var store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store")));
        using var entered = await store.EnterAsync(null, CancellationToken.None);
        var part = new ProofProfilePartFake("a", ProofProfilePartKind.Release);
        var staged = store.Stage();
        var list = await part.MakeAsync(staged);
        var deep = new ProofProfileList([.. list.Entries, new ProofProfileEntry(new string('n', 200) + "/file", 1, new string('0', 64))]);

        var failure = Assert.ThrowsAsync<ProofProfileException>(() => store.InstallAsync(part, staged, deep, CancellationToken.None))!;

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.PathTooLong));
            Assert.That(failure.Message, Does.Not.Contain("nnn").And.Not.Contain(m_folder.Path));
            Assert.That(store.Parts(), Is.Empty);
        });
    }

    #endregion

    #region Tools

    /// <summary>The store of a client whose user's folder has a name of a length.</summary>
    private static ProofProfileStore Client(int name)
    {
        return new ProofProfileStore(new ProofProfileRootTemp($@"C:\Users\{new string('u', name)}\AppData\Local\OmnibusCloud\Client\Cache\Temp"));
    }

    /// <summary>Every part a node puts into its store: of the <c>check</c> profile, and of a replay profile made or taken.</summary>
    private static List<ProofProfilePart> Parts()
    {
        var set = ProofProfileSet.Check(ProofProfilePlatforms.WIN_X64)!.With(Replay());
        return [.. set.Pinned(), .. set.Parts(ProofProfileUse.Compiled), .. set.Parts(ProofProfileUse.Make), .. set.Made(ProofProfileUse.Make)];
    }

    private static ProofProfilePartCache Cache()
    {
        return new ProofProfilePartCache(Replay(), ProofProfilePartKind.Release);
    }

    private static ProofProfileReplay Replay()
    {
        return ProofProfileReplay.Release("4.36.0-rc1", new string('a', 40), new string('b', 40), new ProofProfileArchive { Url = "https://github.com/a", Sha256 = new string('c', 64), Bytes = 1 });
    }

    private ProofProfileMaking Making(ProofProfileStore store)
    {
        return new ProofProfileMaking(null)
        {
            Staged = store.Stage(), Store = store, Fetcher = null!, Tools = m_tools, Report = new ProofProfileReport(), Toolchain = new ProofLeanSetup { Root = m_folder.In("lean") }
        };
    }

    #endregion
}
