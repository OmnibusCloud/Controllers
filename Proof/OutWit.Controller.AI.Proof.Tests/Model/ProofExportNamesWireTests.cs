using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Model;

/// <summary>
/// The exports a package's and an answer's reference name, as a member of the wire: they travel, they count
/// in a comparison, a copy has a list of its own, and a sender that has no such member names none.
/// </summary>
[TestFixture]
public sealed class ProofExportNamesWireTests
{
    #region Constants

    private static readonly Guid FIRST = Guid.NewGuid();

    private static readonly Guid SECOND = Guid.NewGuid();

    #endregion

    #region Tests

    [Test]
    public void TheNamesTravelAndCountAndAreCopiedTest()
    {
        Holds(named => new ProofBatchData { Ticket = "t", ExportBlobIds = named }, package => package.ExportBlobIds);
        Holds(named => new ProofResultBatchData { Ticket = "t", ExportBlobIds = named }, answer => answer.ExportBlobIds);
    }

    [Test]
    public void ASenderOfTheFirstLayoutNamesNoneTest()
    {
        // The first byte of an object is the number of its members, and a missing list is the last four.
        var package = MemoryPackSerializer.Serialize(new ProofBatchData { Ticket = "t", EntryCount = 3 });
        var answer = MemoryPackSerializer.Serialize(new ProofResultBatchData { Ticket = "t", ResultCount = 3 });
        Assert.That((package[0], answer[0]), Is.EqualTo(((byte)15, (byte)12)));

        var oldPackage = MemoryPackSerializer.Deserialize<ProofBatchData>([14, .. package[1..^4]])!;
        var oldAnswer = MemoryPackSerializer.Deserialize<ProofResultBatchData>([11, .. answer[1..^4]])!;

        Assert.Multiple(() =>
        {
            Assert.That((oldPackage.Ticket, oldPackage.EntryCount, oldPackage.ExportBlobIds), Is.EqualTo(("t", 3, (List<Guid>?)null)));
            Assert.That((oldAnswer.Ticket, oldAnswer.ResultCount, oldAnswer.ExportBlobIds), Is.EqualTo(("t", 3, (List<Guid>?)null)));
            Assert.That(oldPackage.Clone().Is(oldPackage), Is.True);
            Assert.That(oldAnswer.Clone().Is(oldAnswer), Is.True);
        });
    }

    #endregion

    #region Tools

    private static void Holds<T>(Func<List<Guid>?, T> make, Func<T, List<Guid>?> names) where T : ModelBase
    {
        var value = make([FIRST, SECOND]);
        var read = MemoryPackSerializer.Deserialize<T>(MemoryPackSerializer.Serialize(value))!;
        var copy = (T)value.Clone();

        Assert.Multiple(() =>
        {
            Assert.That(names(read), Is.EqualTo(new[] { FIRST, SECOND }));
            Assert.That(read.Is(value), Is.True);
            Assert.That(copy.Is(value), Is.True);
            Assert.That(names(copy), Is.Not.SameAs(names(value)));
            foreach (var other in new[] { null, [], [FIRST], [FIRST, FIRST], new List<Guid> { SECOND, FIRST } })
            {
                Assert.That(value.Is(make(other)), Is.False);
                Assert.That(make(other).Is(value), Is.False);
            }

            Assert.That(names(MemoryPackSerializer.Deserialize<T>(MemoryPackSerializer.Serialize(make(null)))!), Is.Null);
            Assert.That(names((T)make(null).Clone()), Is.Null);
            Assert.That(make(null).Is(make(null)), Is.True);
        });
    }

    #endregion
}
