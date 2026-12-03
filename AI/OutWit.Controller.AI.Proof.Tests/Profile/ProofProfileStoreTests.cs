using System.Diagnostics;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The store of toolchains and profiles: what it takes for a part, what it removes and what it never
/// touches (a link is removed as a link, a path outside is not removed at all), its locks, and the
/// disk it asks for.
/// </summary>
[TestFixture]
public sealed class ProofProfileStoreTests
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
        m_folder.Write("outside/deep/secret", "not the store's");
        m_store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store")));
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Part Tests

    [Test]
    public async Task APartIsHeldAsItWasMadeTest()
    {
        var part = new Part("a");

        var held = await InstallAsync(part);
        var found = m_store.Find(part, out var problem);

        Assert.Multiple(() =>
        {
            Assert.That(problem, Is.Null);
            Assert.That(found?.Folder, Is.EqualTo(held.Folder));
            Assert.That(found!.List.Entries, Is.EqualTo(held.List.Entries));
            Assert.That(File.ReadAllText(Path.Combine(found.Files, "bin", "file")), Is.EqualTo("contents of a"));
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "staging")), Is.Empty, "moved, not copied");
            Assert.That(m_store.Held().Select(one => one.Record.Id), Is.EqualTo(new[] { "id of a" }));
            Assert.That(m_store.Find(new Part("b"), out var other), Is.Null);
            Assert.That(other, Is.Null, "nothing of another part is there");
        });
    }

    [TestCase("no record")]
    [TestCase("half a record")]
    [TestCase("another list")]
    [TestCase("a file gone from the folder and the list")]
    [TestCase("no list")]
    [TestCase("a file missing")]
    [TestCase("a file cut short")]
    [TestCase("the record of another form")]
    public async Task AFolderThatIsNotWholeIsNoPartTest(string damage)
    {
        var part = new Part("a");
        var held = await InstallAsync(part);
        var record = Path.Combine(held.Folder, ProofProfileRecord.FILE);
        var list = Path.Combine(held.Folder, ProofProfileHeld.LIST);
        switch (damage)
        {
            case "no record": File.Delete(record); break;
            case "half a record": File.WriteAllText(record, File.ReadAllText(record)[..40]); break;
            case "another list": File.AppendAllText(list, $"z\t1\t{new string('0', 64)}\n"); break;
            case "a file gone from the folder and the list":
                File.Delete(Path.Combine(held.Files, "bin", "file"));
                File.WriteAllLines(list, [$"z\t0\t{ProofProfileSample.Digest([])}"]);
                File.WriteAllText(list, File.ReadAllText(list).ReplaceLineEndings("\n"));
                File.WriteAllText(Path.Combine(held.Files, "z"), "");
                break;
            case "no list": File.Delete(list); break;
            case "a file missing": File.Delete(Path.Combine(held.Files, "bin", "file")); break;
            case "a file cut short": File.WriteAllText(Path.Combine(held.Files, "bin", "file"), "cont"); break;
            default: File.WriteAllText(record, File.ReadAllText(record).Replace("proof-store/1", "proof-store/2", StringComparison.Ordinal)); break;
        }

        Assert.Multiple(() =>
        {
            Assert.That(m_store.Find(part, out var problem), Is.Null);
            Assert.That(problem, Is.Not.Null.And.Not.Contain(m_folder.Path));
            Assert.That(m_store.Held(), Is.Empty);
        });
    }

    [Test]
    public async Task APartMadeAgainStandsBesideTheBrokenOneTest()
    {
        var part = new Part("a");
        var broken = await InstallAsync(part);
        File.Delete(Path.Combine(broken.Files, "bin", "file"));

        var again = await InstallAsync(part);

        Assert.Multiple(() =>
        {
            Assert.That(again.Folder, Is.Not.EqualTo(broken.Folder));
            Assert.That(m_store.Find(part, out var problem)?.Folder, Is.EqualTo(again.Folder));
            Assert.That(problem, Is.Null, "a whole one is there");
            Assert.That(m_store.Sweep([again]), Is.EqualTo(new[] { Path.GetFileName(broken.Folder) }));
            Assert.That(Directory.Exists(broken.Folder), Is.False);
            Assert.That(m_store.Find(part, out _)?.Folder, Is.EqualTo(again.Folder));
        });
    }

    [Test]
    public async Task APartInUseIsNotRemovedTest()
    {
        var old = await InstallAsync(new Part("a"));
        var kept = await InstallAsync(new Part("b"));
        var first = m_store.Use(old);
        var second = m_store.Use(old);

        Assert.That(m_store.Sweep([kept]), Is.Empty, "two use it");
        first.Dispose();
        Assert.That(m_store.Sweep([kept]), Is.Empty, "one still does");
        Assert.That(m_store.Find(new Part("a"), out _), Is.Not.Null, "and it is whole");

        second.Dispose();
        Assert.That(m_store.Sweep([kept]), Is.EqualTo(new[] { Path.GetFileName(old.Folder) }));
        Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "use")), Is.Empty, "with the file of its users");
    }

    [Test]
    public async Task WhatEndedPreparationsLeftIsTidiedTest()
    {
        using var entered = await m_store.EnterAsync(null, CancellationToken.None);
        var mine = new ProofProfileArchive { Url = "https://github.com/a", Sha256 = new string('a', 64), Bytes = 1 };
        var other = new ProofProfileArchive { Url = "https://github.com/b", Sha256 = new string('b', 64), Bytes = 1 };
        File.WriteAllText(m_store.FileOf(mine), "half of it");
        File.WriteAllText(m_store.FileOf(other), "of an older version");
        File.WriteAllText(Path.Combine(m_store.Stage(), "left"), "by a process that was ended");

        m_store.Tidy([mine]);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(m_store.FileOf(mine)), Is.EqualTo("half of it"));
            Assert.That(File.Exists(m_store.FileOf(other)), Is.False);
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "staging")), Is.Empty);
        });
    }

    #endregion

    #region Removal Tests

    [Test]
    public async Task ALinkInTheStoreIsRemovedAsALinkTest()
    {
        var outside = m_folder.In("outside");
        using (await m_store.EnterAsync(null, CancellationToken.None))
        {
            // In the place of a part, in a part, and in what a preparation left: each leads to a folder outside.
            var held = await InstallAsync(new Part("a"));
            ProofProfileFolder.LinkFolder(m_folder.In("store", "parts", "lean-linked"), outside);
            ProofProfileFolder.LinkFolder(Path.Combine(held.Files, "linked"), outside);
            var staged = m_store.Stage();
            ProofProfileFolder.LinkFolder(Path.Combine(staged, "files", "linked"), outside);
            ProofProfileFolder.LinkFolder(m_folder.In("store", "staging", "linked"), m_folder.In("outside", "deep"));

            m_store.Tidy([]);
            m_store.Sweep([]);
        }

        Assert.Multiple(() =>
        {
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "staging")), Is.Empty);
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "parts")), Is.Empty);
            Assert.That(File.ReadAllText(m_folder.In("outside", "deep", "secret")), Is.EqualTo("not the store's"));
            Assert.That(Directory.GetFileSystemEntries(outside, "*", SearchOption.AllDirectories), Has.Length.EqualTo(2));
        });
    }

    [Test]
    public void APathThatLeadsOutOfTheStoreIsNotRemovedTest()
    {
        var store = m_folder.In("store");
        Directory.CreateDirectory(m_folder.In("store", "staging"));
        ProofProfileFolder.LinkFolder(m_folder.In("store", "door"), m_folder.In("outside"));
        Directory.CreateDirectory(m_folder.In("store-beside"));

        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileRemoval.Remove(store, m_folder.In("outside")), Is.False, "beside it");
            Assert.That(ProofProfileRemoval.Remove(store, Path.Combine(store, "..", "outside")), Is.False, "out of it by its own name");
            Assert.That(ProofProfileRemoval.Remove(store, Path.Combine(store, "door", "deep")), Is.False, "through a link");
            Assert.That(ProofProfileRemoval.Remove(store, Path.Combine(store, "door", "deep", "secret")), Is.False, "a file through a link");
            Assert.That(ProofProfileRemoval.Remove(store, m_folder.In("store-beside")), Is.False, "a name that begins with the store's");
            Assert.That(ProofProfileRemoval.Remove(store, store), Is.False, "the store itself");
            Assert.That(ProofProfileRemoval.Remove(store, m_folder.Path), Is.False, "what it is in");

            Assert.That(File.Exists(m_folder.In("outside", "deep", "secret")), Is.True);
            Assert.That(Directory.Exists(m_folder.In("store-beside")), Is.True);
            Assert.That(Directory.Exists(store), Is.True);

            Assert.That(ProofProfileRemoval.Remove(store, Path.Combine(store, "door")), Is.True, "the link itself");
            Assert.That(Path.Exists(Path.Combine(store, "door")), Is.False);
            Assert.That(File.Exists(m_folder.In("outside", "deep", "secret")), Is.True);
            Assert.That(ProofProfileRemoval.Remove(store, Path.Combine(store, "staging")), Is.True);
            Assert.That(ProofProfileRemoval.Remove(store, Path.Combine(store, "not there")), Is.True, "nothing of it is left");
        });
    }

    [Test]
    public void AStoreBehindALinkRemovesWhatIsItsOwnTest()
    {
        var real = m_folder.In("real", "store");
        Directory.CreateDirectory(Path.Combine(real, "staging", "left"));
        ProofProfileFolder.LinkFolder(m_folder.In("way"), m_folder.In("real"));

        Assert.That(ProofProfileRemoval.Remove(m_folder.In("way", "store"), m_folder.In("way", "store", "staging", "left")), Is.True);
        Assert.That(Directory.Exists(Path.Combine(real, "staging", "left")), Is.False);
    }

    [Test]
    public void AReadOnlyFileIsRemovedTest()
    {
        var file = m_folder.Write("store/staging/a/b", "x");
        new FileInfo(file).IsReadOnly = true;

        Assert.That(ProofProfileRemoval.Remove(m_folder.In("store"), m_folder.In("store", "staging", "a")), Is.True);
    }

    [Test]
    public void LinksThatLeadInACircleAreNotFollowedForEverTest()
    {
        if (OperatingSystem.IsWindows())
            Assert.Ignore("a junction is made to a folder that is there");

        Directory.CreateDirectory(m_folder.In("store"));
        Directory.CreateSymbolicLink(m_folder.In("store", "a"), "b");
        Directory.CreateSymbolicLink(m_folder.In("store", "b"), "a");

        Assert.Multiple(() =>
        {
            Assert.That(() => ProofProfilePaths.Resolve(m_folder.In("store", "a", "x")), Throws.InstanceOf<IOException>());
            Assert.That(ProofProfileRemoval.Remove(m_folder.In("store"), m_folder.In("store", "a", "x")), Is.False);
            Assert.That(ProofProfileRemoval.Remove(m_folder.In("store"), m_folder.In("store", "a")), Is.True, "the link itself");
        });
    }

    #endregion

    #region Lock Tests

    [Test]
    public async Task OnePreparationHasTheStoreAtATimeTest()
    {
        var first = await m_store.EnterAsync(null, CancellationToken.None);
        var told = new TaskCompletionSource();
        var second = m_store.EnterAsync(told.SetResult, CancellationToken.None);

        await told.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.That(second.IsCompleted, Is.False);

        first.Dispose();
        (await second.WaitAsync(TimeSpan.FromSeconds(10))).Dispose();
    }

    [Test]
    public async Task AWaitForTheStoreCanBeCancelledTest()
    {
        using var first = await m_store.EnterAsync(null, CancellationToken.None);
        using var source = new CancellationTokenSource();
        var second = m_store.EnterAsync(source.Cancel, source.Token);
        var watch = Stopwatch.StartNew();

        Assert.That(async () => await second, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)));
    }

    [Test]
    public void ALockThatCannotBeOpenedIsNotWaitedForTest()
    {
        // A folder in the file's place: no holder will ever give it back.
        Directory.CreateDirectory(m_folder.In("store", "lock"));
        using var source = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var failure = Assert.ThrowsAsync<ProofProfileException>(() => m_store.EnterAsync(null, source.Token))!;

        Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.Files));
        Assert.That(() => ProofProfileLock.TryAlone(m_folder.In("not there", "lock")), Throws.InstanceOf<IOException>());
    }

    [Test]
    public void AStoreThatCannotBeMadeIsAFailureInWordsTest()
    {
        var store = new ProofProfileStore(new ProofProfileRootFixed(m_folder.Write("a file", "in the folder's place")));

        var failure = Assert.ThrowsAsync<ProofProfileException>(() => store.EnterAsync(null, CancellationToken.None))!;

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.Files));
            Assert.That(failure.Message, Does.StartWith("the store's folder could not be opened").And.Not.Contain(m_folder.Path));
        });
    }

    #endregion

    #region Disk Tests

    [Test]
    public void TheDiskAskedForIsTheMostThePartsTakeTogetherTest()
    {
        var first = new ProofProfileNeed(600, 3000, 3000);
        var second = new ProofProfileNeed(500, 7000, 6000);
        var third = new ProofProfileNeed(0, 100, 50);

        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileNeed.Of([first, second, third]) - ProofProfileNeed.MARGIN, Is.EqualTo(3000 + 500 + 7000), "while the second is unpacked beside the first");
            Assert.That(ProofProfileNeed.Of([first]) - ProofProfileNeed.MARGIN, Is.EqualTo(3600));
            Assert.That(ProofProfileNeed.Of([first, third]) - ProofProfileNeed.MARGIN, Is.EqualTo(3600), "the first's archive is gone when the third is built");
            Assert.That(ProofProfileNeed.Of([]), Is.Zero, "nothing to make, nothing to ask for");
        });
    }

    [Test]
    public void TheFreeDiskOfAFolderIsThatOfItsVolumeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileDisk.Free(m_folder.Path), Is.GreaterThan(0));
            Assert.That(ProofProfileDisk.Free(m_folder.In("not", "made", "yet")), Is.GreaterThan(0));
        });
    }

    #endregion

    #region Tools

    private async Task<ProofProfileHeld> InstallAsync(Part part)
    {
        Directory.CreateDirectory(m_folder.In("store", "parts"));
        Directory.CreateDirectory(m_folder.In("store", "use"));
        var staged = m_store.Stage();
        var list = await part.MakeAsync(staged);
        return await m_store.InstallAsync(part, staged, list, CancellationToken.None);
    }

    #endregion

    #region Types

    /// <summary>A part of one small file.</summary>
    private sealed class Part(string name) : ProofProfilePart
    {
        public override ProofProfilePartKind Kind => ProofProfilePartKind.Toolchain;

        public override string Id => "id of " + name;

        public override string Key => ProofProfileSample.Digest([(byte)name[0]]);

        public override int Longest => 8;

        public Task<ProofProfileList> MakeAsync(string staged)
        {
            Directory.CreateDirectory(Path.Combine(staged, "files", "bin"));
            File.WriteAllText(Path.Combine(staged, "files", "bin", "file"), "contents of " + name);
            return Task.FromResult(ProofProfileList.Of(Path.Combine(staged, "files"), null, CancellationToken.None));
        }

        public override Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
        {
            return MakeAsync(making.Staged);
        }

        public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
        {
            return new ProofProfileNeed(0, 0, 0);
        }
    }

    #endregion
}
