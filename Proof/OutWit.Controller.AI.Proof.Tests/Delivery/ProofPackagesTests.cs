using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Delivery;

/// <summary>
/// A package as the host makes it: the reference says of the blob what a node will find, of the job what a
/// node will hold it to; a package of no entries, or of more than a node takes, is not made; and the file goes
/// whether the store took it or not.
/// </summary>
[TestFixture]
public sealed class ProofPackagesTests
{
    #region Fields

    private ProofProfileFolder m_folder = null!;
    private ProofTestBlobService m_blobs = null!;
    private string m_work = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_blobs = new ProofTestBlobService(m_folder.In("blobs"));
        m_work = Directory.CreateDirectory(m_folder.In("work")).FullName;
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Tests

    [TestCase(1)]
    [TestCase(ProofPackageCodec.MAX_ENTRIES)]
    public async Task TheReferenceSaysWhatANodeFindsTest(int entries)
    {
        var challenges = Challenges(entries);
        var package = await PublishAsync(challenges);
        var path = m_blobs.PathOf(package.EntriesBlobId);

        ProofPackageRules.EnsureAcceptable(package, [ProofResultWords.CHALLENGE_EXPORT]);
        ProofPackageRules.EnsureBlob(package, path);
        ProofPackageReader.EnsureIndices([.. challenges.Select(entry => entry.Index)], package.IndexDigest);
        var read = ProofPackageReader.Read<ProofChallengeEntryData>(path, ProofPackageKind.Challenges, package.EntryCount, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);

        Assert.Multiple(() =>
        {
            Assert.That(read.Zip(challenges).All(pair => pair.First.Is(pair.Second)), Is.True);
            Assert.That(package.EntryCount, Is.EqualTo(entries));
            Assert.That(package.Verification, Is.EqualTo(ProofResultWords.CHALLENGE_EXPORT));
            Assert.That((package.RequiredControllerVersion, package.ProfileId, package.ProfileManifestSha256), Is.EqualTo((ControllerBuildInfo.VERSION, ProofProfilePins.ID, ProofProfilePins.MANIFEST_SHA256)));
            Assert.That(Directory.GetFileSystemEntries(m_work), Is.Empty);
        });
    }

    [TestCase(0)]
    [TestCase(ProofPackageCodec.MAX_ENTRIES + 1)]
    public void APackageANodeWouldNotTakeIsNotMadeTest(int entries)
    {
        Assert.That(() => PublishAsync(Challenges(entries)), Throws.ArgumentException.With.Message.StartsWith($"a package holds 1 to 256 entries, not {entries}"));
        Assert.That(m_blobs.Count, Is.Zero);
    }

    [Test]
    public async Task TheOptionsOfAReferenceAreItsOwnTest()
    {
        var options = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData());
        var package = await PublishAsync(Challenges(1), options);
        options.HardCapSeconds = 7;

        Assert.That(package.Options.HardCapSeconds, Is.Not.EqualTo(7));
    }

    [Test]
    public async Task TheReferenceNamesTheExportsItsEntriesNeedTest()
    {
        // Two candidates of one challenge and one of another.
        var (shared, other) = (ProofRunRows.Export("challenge t0"), ProofRunRows.Export("challenge t1"));
        List<ProofConfirmEntryData> entries =
        [
            new() { Index = 0, Solution = ProofRunRows.Export("item 0"), Challenge = shared },
            new() { Index = 1, Solution = ProofRunRows.Export("item 1"), Challenge = shared.Clone() },
            new() { Index = 2, Solution = ProofRunRows.Export("item 2"), Challenge = other }
        ];

        var package = await ProofPackages.PublishAsync(m_blobs, m_work, ProofPackageKind.Confirmations, ProofResultWords.CONFIRM, entries, entry => entry.Index, ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData()));

        Assert.Multiple(() =>
        {
            Assert.That(package.ExportBlobIds, Is.EqualTo(new[] { entries[0].Solution.BlobId, shared.BlobId, entries[1].Solution.BlobId, entries[2].Solution.BlobId, other.BlobId }), "each once");
            Assert.That(ProofTestBlobWalk.Find(package), Is.EquivalentTo(package.ExportBlobIds!.Append(package.EntriesBlobId)), "a server finds them all");
            Assert.That(() => ProofPackageRules.EnsureAcceptable(package, [ProofResultWords.CONFIRM]), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureNamed(package, entries), Throws.Nothing);
        });
        Assert.That((await PublishAsync(Challenges(3))).ExportBlobIds, Is.Null, "a challenge needs none");
    }

    [Test]
    public void AFileTheStoreDidNotTakeGoesTooTest()
    {
        m_blobs.BeforeUpload = path => File.Exists(path) ? throw new IOException("the store is full") : Task.CompletedTask;

        Assert.That(() => PublishAsync(Challenges(3)), Throws.InstanceOf<IOException>().With.Message.EqualTo("the store is full"));
        Assert.That(Directory.GetFileSystemEntries(m_work), Is.Empty);
    }

    #endregion

    #region Tools

    private Task<ProofBatchData> PublishAsync(List<ProofChallengeEntryData> entries, ProofCheckOptionsData? options = null)
    {
        return ProofPackages.PublishAsync(m_blobs, m_work, ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, entries, entry => entry.Index, options ?? ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData()));
    }

    private static List<ProofChallengeEntryData> Challenges(int count)
    {
        return [.. Enumerable.Range(0, count).Select(index => new ProofChallengeEntryData { Index = index, Challenge = $"theorem t{index} : True := by sorry" })];
    }

    #endregion
}
