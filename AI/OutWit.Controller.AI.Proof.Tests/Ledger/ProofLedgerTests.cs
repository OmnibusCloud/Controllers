using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Ledger;

/// <summary>
/// The ledger of a run as its activities use it: the order of the fan-outs, the seed and when it is drawn, the
/// records that are written once, and their reading with the distrust any file is read with.
/// </summary>
[TestFixture]
public sealed class ProofLedgerTests
{
    #region Fields

    private ProofRunRig m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_run = new ProofRunRig();
    }

    [TearDown]
    public void TearDown()
    {
        m_run.Dispose();
    }

    #endregion

    #region Ledger Tests

    [Test]
    public void ARunWithOptionsOfNoRunDoesNotBeginTest()
    {
        Assert.That(() => ProofLedger.Begin(Guid.NewGuid(), new ProofCheckOptionsData { RecheckRate = 7 }, m_run.Blobs), Throws.InvalidOperationException);
    }

    [Test]
    public async Task EachFanOutIsTakenInOnceAndInItsOrderTest()
    {
        var run = await m_run.BeginAsync();
        foreach (var fanOut in ProofFanOut.ALL)
        {
            foreach (var other in ProofFanOut.ALL.Where(other => other != fanOut))
                Assert.That(() => m_run.TakeAsync(run, other, [], []), Throws.InvalidOperationException.With.Message.Contains($"'{other.Word}'"), $"{other.Word} instead of {fanOut.Word}");

            (run, _) = await m_run.TakeAsync(run, fanOut, [], []);
        }

        Assert.That(() => m_run.TakeAsync(run, ProofFanOut.ITEMS, [], []), Throws.InvalidOperationException.With.Message.StartsWith("Every fan-out of the run is in"));
    }

    [Test]
    public async Task TheSeedIsDrawnWithTheRepairsAndStaysTest()
    {
        var run = await m_run.BeginAsync();
        var (items, _) = await m_run.TakeAsync(run, ProofFanOut.ITEMS, [], []);
        var (repairs, _) = await m_run.TakeAsync(items, ProofFanOut.REPAIRS, [], []);
        var (again, _) = await m_run.TakeAsync(items, ProofFanOut.REPAIRS, [], []);
        var (rechecks, _) = await m_run.TakeAsync(repairs, ProofFanOut.RECHECKS, [], []);

        Assert.Multiple(async () =>
        {
            Assert.That(await Seed(run), Is.Empty);
            Assert.That(await Seed(items), Is.Empty, "no machine can have known it while it answered");
            Assert.That(await Seed(repairs), Has.Length.EqualTo(64));
            Assert.That(await Seed(rechecks), Is.EqualTo(await Seed(repairs)), "every activity behind them finds the same");
            Assert.That(await Seed(again), Is.Not.EqualTo(await Seed(repairs)), "it is drawn and follows from nothing");
        });
    }

    [Test]
    public async Task TheRecordsOfAFanOutAreStoredOnceTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(3));
        var (items, section) = await m_run.TakeAsync(await m_run.BeginAsync(), ProofFanOut.ITEMS, [sent], [await m_run.CheckAsync(sent)]);
        var stored = m_run.Blobs.Count;
        var (repairs, empty) = await m_run.TakeAsync(items, ProofFanOut.REPAIRS, [], []);

        var ledger = await ProofLedger.OpenAsync(repairs, m_run.Blobs);
        using var reader = await ledger.ReadAsync(ProofFanOut.ITEMS);
        Assert.Multiple(() =>
        {
            Assert.That(m_run.Blobs.Count, Is.EqualTo(stored + 1), "the ledger alone: a fan-out with nothing to send has no records");
            Assert.That(empty.BlobId, Is.EqualTo(Guid.Empty));
            Assert.That(ledger.Section(ProofFanOut.ITEMS)!.Is(section), Is.True);
            Assert.That(ledger.Section(ProofFanOut.RECHECKS), Is.Null);
            Assert.That(reader.Next()!.Index, Is.Zero);
            Assert.That(Directory.GetFiles(m_run.Folder).Length, Is.LessThanOrEqualTo(2), "the files of the records; the folder goes with the call");
        });
    }

    #endregion

    #region Reader Tests

    [Test]
    public async Task RecordsAreReadBesideOthersByTheirIndexTest()
    {
        var section = await SectionAsync(0, 3, 4, 9);
        using var reader = await ProofLedgerReader.OpenAsync(section, m_run.Blobs);

        Assert.That(Enumerable.Range(0, 12).Select(index => reader.At(index)?.Index), Is.EqualTo(new int?[] { 0, null, null, 3, 4, null, null, null, null, 9, null, null }));
        Assert.That(reader.Next(), Is.Null);
    }

    [Test]
    public async Task AFanOutWithNothingToSendHasNoRecordsTest()
    {
        using var none = await ProofLedgerReader.OpenAsync(null, m_run.Blobs);
        using var empty = await ProofLedgerReader.OpenAsync(new ProofLedgerSectionData { Word = "repairs" }, m_run.Blobs);

        Assert.That((none.Next(), none.At(0), empty.Next(), empty.At(5)), Is.EqualTo(((ProofLedgerRecordData?)null, (ProofLedgerRecordData?)null, (ProofLedgerRecordData?)null, (ProofLedgerRecordData?)null)));
    }

    [Test]
    public async Task RecordsThatAreNotThoseTheLedgerNamesAreRefusedTest()
    {
        var section = await SectionAsync(0, 1, 2);
        Refused(section, changed => changed.Bytes++);
        Refused(section, changed => changed.Sha256 = ProofRunRows.Digest("another"));
        Refused(section, changed => changed.Entries--);
        Refused(section, changed => changed.Entries++);
        Refused(await SectionAsync(0, 2, 1), _ => { });
        Refused(await SectionAsync(0, 1, 1), _ => { });
        Refused(await StoreAsync(2, ProofPackageKind.Rows, [new ProofLedgerRecordData(), new ProofLedgerRecordData { Index = 1 }]), _ => { });
        Refused(await StoreAsync(2, ProofPackageKind.Records, ["a", "b"]), _ => { });
    }

    #endregion

    #region Tools

    private async Task<string> Seed(Guid run)
    {
        return (await ProofLedger.OpenAsync(run, m_run.Blobs)).Data.Seed;
    }

    private Task<ProofLedgerSectionData> SectionAsync(params int[] indices)
    {
        return StoreAsync(indices.Length, ProofPackageKind.Records, indices.Select(index => new ProofLedgerRecordData { Index = index }).ToList());
    }

    private async Task<ProofLedgerSectionData> StoreAsync<T>(int entries, ProofPackageKind kind, IReadOnlyCollection<T> records) where T : class
    {
        var path = Path.Combine(m_run.Folder, "records");
        ProofPackageWriter.Write(path, kind, records);
        return new ProofLedgerSectionData { Word = "items", Entries = entries, Bytes = new FileInfo(path).Length, Sha256 = ProofPackageCodec.HashFile(path), BlobId = await m_run.Blobs.UploadFileAsync(path) };
    }

    private void Refused(ProofLedgerSectionData section, Action<ProofLedgerSectionData> change)
    {
        var changed = section.Clone();
        change(changed);
        Assert.That(async () =>
        {
            using var reader = await ProofLedgerReader.OpenAsync(changed, m_run.Blobs);
            while (reader.Next() != null)
            {
            }
        }, Throws.InvalidOperationException.With.Message.StartsWith("The records of 'items' in the run's ledger cannot be used"));
    }

    #endregion
}
