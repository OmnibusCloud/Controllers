using System.Text;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The packages a set becomes, read as a node reads them: its rules take every reference and every blob; each
/// taken item is in exactly one package, as the reader gave it; the attempts at one challenge that stand
/// together in the set go to different packages; the same set gives the same entries; and a split that ends,
/// however it ends, leaves nothing behind.
/// </summary>
[TestFixture]
public sealed class ProofSplitTests
{
    #region Fields

    private string m_folder = null!;
    private string m_work = null!;
    private ProofTestBlobService m_blobs = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"proof-split-{Guid.NewGuid():N}");
        m_work = Directory.CreateDirectory(Path.Combine(m_folder, "work")).FullName;
        m_blobs = new ProofTestBlobService(Path.Combine(m_folder, "blobs"));
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    #endregion

    #region Package Tests

    [Test]
    public async Task EveryTakenItemIsInOnePackageAsTheReaderGaveItTest()
    {
        var set = Set(300, attempts: 4, refused: [0, 17, 299]);
        var taken = ProofItemSets.Read(set).Rows.Where(row => row.IsAccepted).Select(row => row.Item!).ToList();

        var split = await SplitAsync(set);
        var packages = split.Packages.Select(Entries).ToList();

        Assert.Multiple(() =>
        {
            Assert.That((split.Summary.Rows, split.Summary.Accepted, split.Summary.Refused), Is.EqualTo((300, 297, 3)));
            Assert.That(packages.Select(package => package.Count), Is.EqualTo(new[] { 75, 74, 74, 74 }));
            Assert.That(packages.SelectMany(package => package).OrderBy(item => item.Index).Zip(taken).All(pair => pair.First.Is(pair.Second)), Is.True);
            Assert.That(packages.SelectMany(package => package).Select(item => item.Index), Is.Unique);
            Assert.That(packages, Has.All.Ordered.By(nameof(ProofItemData.Index)), "a package keeps the set's order");
        });
    }

    [Test]
    public async Task AttemptsThatStandTogetherGoToDifferentPackagesTest()
    {
        var split = await SplitAsync(Set(300, attempts: 4));
        var packageOf = split.Packages.SelectMany((package, at) => Entries(package).Select(item => (item.Index, Package: at))).ToDictionary(pair => pair.Index, pair => pair.Package);

        Assert.Multiple(() =>
        {
            Assert.That(split.Packages, Has.Count.EqualTo(4));
            for (var challenge = 0; challenge < 75; challenge++)
                Assert.That(Enumerable.Range(challenge * 4, 4).Select(index => packageOf[index]), Is.Unique, $"challenge {challenge}");
        });
    }

    [Test]
    public async Task AReferenceCarriesWhatTheRunGivesEveryNodeTest()
    {
        var options = new ProofCheckOptionsData { HardCapSeconds = 30, MaxHeartbeats = 400_000 };
        var split = await SplitAsync(Set(130), options);

        Assert.That(split.Packages, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            foreach (var package in split.Packages)
            {
                Assert.That(package.Verification, Is.EqualTo(ProofResultWords.CHECK));
                Assert.That(package.ProfileId, Is.EqualTo(ProofProfilePins.ID));
                Assert.That(package.Options!.Is(ProofCheckOptionsRules.Resolve(options)), Is.True, "the options with every default written in");
            }

            Assert.That(split.Packages.Select(package => package.Ticket), Is.Unique);
            Assert.That(split.Packages.Select(package => package.EntriesBlobId), Is.Unique);
            Assert.That(split.Packages.Select(package => package.IndexDigest), Is.Unique);
        });
    }

    [Test]
    public async Task TheSameSetGivesTheSameEntriesTest()
    {
        var set = Set(200, attempts: 3, refused: [5]);
        var first = await SplitAsync(set);
        var second = await SplitAsync(set);

        Assert.Multiple(() =>
        {
            Assert.That(second.Packages.Select(Entry), Is.EqualTo(first.Packages.Select(Entry)));
            Assert.That(second.Packages.Select(package => package.Ticket).Intersect(first.Packages.Select(package => package.Ticket)), Is.Empty, "a ticket is one package's of one run");
        });
        return;

        static (string, long, int, string) Entry(ProofBatchData package)
        {
            return (package.EntriesSha256, package.EntriesBytes, package.EntryCount, package.IndexDigest);
        }
    }

    [Test]
    public async Task TheLargestItemASetMayHoldGoesWithTheOthersTest()
    {
        var conjuncts = string.Concat(Enumerable.Repeat("True \u2227 ", (ProofLangLimits.CHALLENGE_BYTES - 64) / 9));
        var challenge = $"theorem large : {conjuncts}True := by sorry";
        var solution = "by\n" + string.Concat(Enumerable.Repeat("  skip\n", (ProofLangLimits.SOLUTION_BYTES - 64) / 7)) + "  simp";
        var open = string.Join(',', Enumerable.Range(0, ProofInputLimits.OPEN_ENTRIES).Select(at => $"\"N{at}.{string.Join('.', Enumerable.Repeat("Nat", 60))}\""));
        var tags = new string('\u00e9', ProofInputLimits.TAGS_CHARACTERS);
        var set = ProofItemSets.Line("small") + "\n" + ProofItemSets.Line("large", $",\"open\":[{open}],\"tags\":\"{tags}\"", challenge, solution) + "\n";
        Assert.That(ProofItemSets.Read(set).Summary.Accepted, Is.EqualTo(2), string.Join(' ', ProofItemSets.Read(set).Summary.Refusals.Select(refusal => refusal.Reason)));

        var items = Entries((await SplitAsync(set)).Packages.Single());

        Assert.That(items.Select(item => item.Id), Is.EqualTo(new[] { "small", "large" }));
        Assert.That((items[1].Challenge.Length, items[1].Solution.Length, items[1].Tags), Is.EqualTo((challenge.Length, solution.Length, tags)));
    }

    #endregion

    #region Set Tests

    [Test]
    public async Task ASetWhoseEveryRowIsRefusedHasNoPackageTest()
    {
        var split = await SplitAsync("{\n{\n");

        Assert.Multiple(() =>
        {
            Assert.That(split.Packages, Is.Empty);
            Assert.That((split.Summary.Rows, split.Summary.Refused), Is.EqualTo((2, 2)));
            Assert.That(m_blobs.Count, Is.Zero);
        });
    }

    [TestCase("")]
    [TestCase("\n\n")]
    public void ASetWithoutARowIsNoneTest(string set)
    {
        Assert.That(() => SplitAsync(set), Throws.InvalidOperationException.With.Message.EqualTo(ProofSplit.EMPTY));
        Assert.That(Left(), Is.Empty);
    }

    [Test]
    public void OptionsOutOfTheirRangeEndTheJobBeforeTheSetIsReadTest()
    {
        var options = new ProofCheckOptionsData { HardCapSeconds = -1 };

        Assert.That(() => ProofSplit.RunAsync(Path.Combine(m_folder, "none.jsonl"), options, m_blobs, m_work),
            Throws.InvalidOperationException.With.Message.StartsWith("The run's options are refused: ").And.Message.Contains("hard"));
        Assert.That(Left(), Is.Empty);
    }

    #endregion

    #region End Tests

    [Test]
    public void ACancelBetweenPackagesEndsTheSplitTest()
    {
        using var source = new CancellationTokenSource();
        m_blobs.BeforeUpload = _ =>
        {
            source.Cancel();
            return Task.CompletedTask;
        };

        Assert.That(() => SplitAsync(Set(300), cancellation: source.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(m_blobs.Count, Is.EqualTo(1), "the package that was being stored, and none behind it");
        Assert.That(Left(), Is.Empty);
    }

    [Test]
    public void ACancelWhileTheSetIsReadStoresNothingTest()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.That(() => SplitAsync(Set(300), cancellation: source.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(m_blobs.Count, Is.Zero);
        Assert.That(Left(), Is.Empty);
    }

    [Test]
    public void AStoreThatFailsEndsTheSplitAndLeavesNothingTest()
    {
        m_blobs.BeforeUpload = _ => throw new IOException("the store is full");

        Assert.That(() => SplitAsync(Set(10)), Throws.InstanceOf<IOException>());
        Assert.That(Left(), Is.Empty);
    }

    #endregion

    #region Tools

    private async Task<ProofSplit> SplitAsync(string set, ProofCheckOptionsData? options = null, CancellationToken cancellation = default)
    {
        var path = Path.Combine(m_folder, $"{Guid.NewGuid():N}.jsonl");
        await File.WriteAllTextAsync(path, set, new UTF8Encoding(false), CancellationToken.None);
        var split = await ProofSplit.RunAsync(path, options ?? new ProofCheckOptionsData(), m_blobs, m_work, cancellation);
        Assert.That(Left(), Is.Empty, "the working files are gone");
        return split;
    }

    /// <summary>The entries of a package as a node takes them: the reference, the blob and the indices held to its rules.</summary>
    private List<ProofItemData> Entries(ProofBatchData package)
    {
        ProofPackageRules.EnsureAcceptable(package, [ProofResultWords.CHECK]);
        var path = m_blobs.PathOf(package.EntriesBlobId);
        ProofPackageRules.EnsureBlob(package, path);
        var items = ProofPackageReader.Read<ProofItemData>(path, ProofPackageKind.Items, package.EntryCount, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);
        ProofPackageReader.EnsureIndices([.. items.Select(item => item.Index)], package.IndexDigest);
        return items;
    }

    private string[] Left()
    {
        return Directory.GetFileSystemEntries(m_work);
    }

    /// <summary>A set of so many rows, each challenge attempted so often in a row, the named rows no JSON.</summary>
    private static string Set(int rows, int attempts = 1, int[]? refused = null)
    {
        return string.Concat(Enumerable.Range(0, rows).Select(row => (refused ?? []).Contains(row) ? "{\n" : ProofItemSets.Line($"i{row}", "", $"theorem t{row / attempts} : True := by sorry", "by trivial") + "\n"));
    }

    #endregion
}
