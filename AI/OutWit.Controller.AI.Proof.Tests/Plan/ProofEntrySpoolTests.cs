using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The file the taken items of a set lie in while the set is read: what is appended comes back by its place,
/// in any order and between appends, and the file is gone with the spool.
/// </summary>
[TestFixture]
public sealed class ProofEntrySpoolTests
{
    #region Fields

    private string m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"proof-spool-{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_folder);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    #endregion

    #region Tests

    [Test]
    public void AnItemComesBackByItsPlaceTest()
    {
        using var spool = new ProofEntrySpool<ProofItemData>(m_folder);
        var items = Enumerable.Range(0, 20).Select(Item).ToList();
        foreach (var item in items)
            spool.Append(item);

        Assert.That(spool.Count, Is.EqualTo(20));
        Assert.Multiple(() =>
        {
            foreach (var place in new[] { 19, 0, 7, 7, 8, 1 })
                Assert.That(spool.Read(place).Is(items[place]), Is.True, $"place {place}");
        });
    }

    [Test]
    public void AnItemAppendedAfterAReadLiesBehindTheLastTest()
    {
        using var spool = new ProofEntrySpool<ProofItemData>(m_folder);
        spool.Append(Item(0));
        spool.Append(Item(1));

        Assert.That(spool.Read(0).Is(Item(0)), Is.True);
        spool.Append(Item(2));

        Assert.Multiple(() =>
        {
            for (var place = 0; place < 3; place++)
                Assert.That(spool.Read(place).Is(Item(place)), Is.True, $"place {place}");
        });
    }

    [Test]
    public void APlaceThatWasNeverAppendedIsNoneTest()
    {
        using var spool = new ProofEntrySpool<ProofItemData>(m_folder);
        spool.Append(Item(0));

        Assert.That(() => spool.Read(1), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => spool.Read(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void TheFileGoesWithTheSpoolTest()
    {
        var spool = new ProofEntrySpool<ProofItemData>(m_folder);
        spool.Append(Item(0));
        Assert.That(Directory.GetFiles(m_folder), Has.Length.EqualTo(1));

        spool.Dispose();
        spool.Dispose();

        Assert.That(Directory.GetFiles(m_folder), Is.Empty);
    }

    #endregion

    #region Tools

    /// <summary>An item whose size is its own: the places are not multiples of one length.</summary>
    private static ProofItemData Item(int index)
    {
        return new ProofItemData { Index = index, Id = $"item-{index}", Challenge = new string('c', index * 37), Solution = "by simp", Open = index % 2 == 0 ? ["Nat"] : [], Tags = $"t{index}" };
    }

    #endregion
}
