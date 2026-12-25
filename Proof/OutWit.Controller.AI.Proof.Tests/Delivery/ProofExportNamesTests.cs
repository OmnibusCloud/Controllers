using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Delivery;

/// <summary>
/// The exports a reference names: each once, in the order they are met, none for records without a blob, and
/// what is no list a node or a host writes.
/// </summary>
[TestFixture]
public sealed class ProofExportNamesTests
{
    #region Tests

    [Test]
    public void EachExportIsNamedOnceInTheOrderItIsMetTest()
    {
        var (first, second) = (ProofRunRows.Export("a"), ProofRunRows.Export("b"));

        Assert.Multiple(() =>
        {
            Assert.That(ProofExportNames.Of([second, null, first, second.Clone(), new ProofExportBlobData()]), Is.EqualTo(new[] { second.BlobId, first.BlobId }));
            Assert.That(ProofExportNames.Of([]), Is.Null);
            Assert.That(ProofExportNames.Of([null, new ProofExportBlobData()]), Is.Null, "a record without a blob names nothing");
        });
    }

    [Test]
    public void AnEntryWithoutItsExportsNamesWhatItHasTest()
    {
        var challenge = ProofRunRows.Export("a");

        Assert.That(ProofExportNames.Needed([new ProofConfirmEntryData { Solution = null!, Challenge = challenge }]), Is.EqualTo(new[] { challenge.BlobId }), "what is wrong with it is said by another rule");
    }

    [Test]
    public void AListIsBlobsEachOnceAndNoMoreThanThereCanBeTest()
    {
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

        Assert.Multiple(() =>
        {
            Assert.That(ProofExportNames.IsWellFormed(null, 0), Is.True);
            Assert.That(ProofExportNames.IsWellFormed([], 0), Is.True);
            Assert.That(ProofExportNames.IsWellFormed([first, second], 2), Is.True);
            Assert.That(ProofExportNames.IsWellFormed([first, second], 1), Is.False);
            Assert.That(ProofExportNames.IsWellFormed([first, first], 2), Is.False);
            Assert.That(ProofExportNames.IsWellFormed([Guid.Empty], 1), Is.False);
        });
    }

    #endregion
}
