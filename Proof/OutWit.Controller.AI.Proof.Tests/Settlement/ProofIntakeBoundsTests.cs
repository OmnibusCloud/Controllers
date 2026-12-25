using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What the bytes of a node can make the server hold, each bound at its edge: the last that is taken and the
/// first that is not. And that a blob which is no answer at all, however it is made, is refused as any other.
/// </summary>
[TestFixture]
public sealed class ProofIntakeBoundsTests
{
    #region Fields

    private ProofRunRig m_run = null!;

    private ProofBatchData m_sent = null!;

    #endregion

    #region SetUp

    [SetUp]
    public async Task SetUp()
    {
        m_run = new ProofRunRig();
        m_sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
    }

    [TearDown]
    public void TearDown()
    {
        m_run.Dispose();
    }

    #endregion

    #region Size Tests

    [Test]
    public async Task TheRowsOfAPackageHaveABoundTogetherTest()
    {
        // Two rows whose axioms make them as long as a package of two may be, and one byte longer.
        var left = ProofIntakeBounds.RowsBytes(2) - 2 * ProofPackageCodec.FRAME_HEAD_LENGTH;
        var small = Rows(0, 0).Sum(row => MemoryPack.MemoryPackSerializer.Serialize(row).Length);
        var names = (int)(left - small);

        Assert.That((await TakeAsync(Filled(names))).Answered, Is.EqualTo(2), "exactly the bound");
        Assert.That(Refused(await TakeAsync(Filled(names + 1))), Is.EqualTo(ProofRunRefusals.UNREADABLE), "a byte more");
    }

    [Test]
    public async Task ABlobIsNoLongerThanItsRowsMayBeTest()
    {
        var path = Path.Combine(m_run.Folder, "long");
        var most = ProofIntakeBounds.BlobBytes(2);
        var honest = await m_run.CheckAsync(m_sent);
        var bytes = File.ReadAllBytes(m_run.Blobs.PathOf(honest.ResultsBlobId));

        // What stands behind the end of the stream is read by nobody; its length counts all the same.
        File.WriteAllBytes(path, [.. bytes, .. new byte[most - bytes.Length]]);
        Assert.That((await TakeAsync(await m_run.AnswerAsync(path, m_sent.Ticket, 2, honest.ExportBlobIds))).Answered, Is.EqualTo(2));

        File.WriteAllBytes(path, [.. bytes, .. new byte[most - bytes.Length + 1]]);
        Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(path, m_sent.Ticket, 2, honest.ExportBlobIds))), Is.EqualTo(ProofRunRefusals.UNREADABLE));
    }

    [Test]
    public async Task AFanOutKeepsNoMoreThanItsBoundTest()
    {
        var repairs = new List<ProofBatchData> { await m_run.PackageAsync(ProofNodeRig.Items(2)), m_sent };
        repairs[0] = await m_run.PackageAsync([.. ProofNodeRig.Items(4).Skip(2)]);
        ProofResultBatchData[] returned = [await m_run.CheckAsync(repairs[0]), await m_run.CheckAsync(repairs[1])];
        var bytes = returned.Sum(result => result.SizeBytes);

        var whole = await m_run.IntakeAsync(ProofFanOut.ITEMS, repairs, returned, bytes);
        var less = await m_run.IntakeAsync(ProofFanOut.ITEMS, repairs, returned, bytes - 1);

        Assert.Multiple(() =>
        {
            Assert.That((whole.Section.Answered, whole.Section.ReturnedBytes), Is.EqualTo((4, bytes)));
            Assert.That((less.Section.Answered, less.Section.ReturnedBytes, Refused(less.Section)), Is.EqualTo((2, returned[0].SizeBytes, ProofRunRefusals.UNREADABLE)), "the package that would pass it is refused, and the run goes on");
        });
    }

    [Test]
    public async Task TheHeartbeatsOfARowHaveABoundTest()
    {
        var most = m_run.Options.MaxHeartbeats * ProofIntakeBounds.HEARTBEATS_UNIT * ProofIntakeBounds.HEARTBEATS_OVER;

        Assert.That((await TakeAsync(await Changed(row => row.Row.Heartbeats = most))).Answered, Is.EqualTo(2));
        Assert.That(Refused(await TakeAsync(await Changed(row => row.Row.Heartbeats = most + 1))), Is.EqualTo(ProofRunRefusals.CONTENT));
        Assert.That((await TakeAsync(await Changed(row => row.Row.Seconds = ProofIntakeBounds.MAX_SECONDS))).Answered, Is.EqualTo(2));
        Assert.That(Refused(await TakeAsync(await Changed(row => row.Row.Seconds = ProofIntakeBounds.MAX_SECONDS + 1))), Is.EqualTo(ProofRunRefusals.CONTENT));
    }

    #endregion

    #region Content Tests

    [Test]
    public async Task ABlobThatIsNoAnswerIsRefusedHoweverItIsMadeTest()
    {
        var honest = Rows(0, 0);
        var answer = await m_run.CheckAsync(m_sent);
        var image = File.ReadAllBytes(m_run.Blobs.PathOf(answer.ResultsBlobId));
        var path = Path.Combine(m_run.Folder, "made");

        // Bytes that are no package, one cut short, one of another kind, a bomb, and frames that are no rows.
        foreach (var bytes in new[] { [], new byte[] { 1, 2, 3 }, image[..^20], [.. image[..8], .. new byte[2_000]], [(byte)'X', .. image[1..]] })
        {
            File.WriteAllBytes(path, bytes);
            Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(path, m_sent.Ticket, 2, answer.ExportBlobIds))), Is.EqualTo(ProofRunRefusals.UNREADABLE), $"{bytes.Length} bytes");
        }

        Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(ProofPackageKind.Items, m_sent.Ticket, honest))), Is.EqualTo(ProofRunRefusals.UNREADABLE), "another kind");
        Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, Enumerable.Repeat(new string('0', 300_000), 2).ToList()))), Is.EqualTo(ProofRunRefusals.UNREADABLE), "a bomb");
        Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, new List<string> { "a", "b" }))), Is.Not.Empty, "texts for rows");
    }

    [Test]
    public async Task ATextThatIsNoTextIsRefusedTest()
    {
        // The node's serializer writes no half of a character; another program can, in the other of the two forms a text travels in.
        foreach (var (first, second, taken) in new[] { ("a" + (char)0xD83D + (char)0xDE00, "m", true), ("a" + (char)0xD83D, "m", false), ("a", "m" + (char)0xDE00, false), ("a", (char)0xDE00 + "m" + (char)0xD83D, false) })
        {
            var rows = Rows(0, 0);
            rows[0].Row.Axioms = [first];
            rows[1] = ProofRunRows.Check(m_sent.Ticket, ProofNodeRig.Items(2)[1], ProofResultWords.REJECTED);
            rows[1].Row.Error!.Message = second;
            var path = Path.Combine(m_run.Folder, "made");
            using (var file = File.Create(path))
            {
                ProofPackageCodec.WriteHeader(file, ProofPackageKind.Rows);
                using var stream = ProofPackageCodec.Compressing(file);
                foreach (var row in rows)
                    ProofPackageCodec.WriteFrame(stream, MemoryPack.MemoryPackSerializer.Serialize(row, MemoryPack.MemoryPackSerializerOptions.Utf16));
            }

            Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(path, m_sent.Ticket, 2))), Is.EqualTo(taken ? "" : ProofRunRefusals.CONTENT));
        }
    }

    [Test]
    public async Task AnAnswerHoldsExactlyThePackagesItemsTest()
    {
        var rows = Rows(0, 0);

        Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, rows[..1]))), Is.EqualTo(ProofRunRefusals.CONTENT), "it says one");
        Assert.That(Refused(await TakeAsync(Said(2, await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, rows[..1])))), Is.EqualTo(ProofRunRefusals.CONTENT), "it says two and holds one");
        Assert.That(Refused(await TakeAsync(Said(2, await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, [.. rows, rows[0]])))), Is.EqualTo(ProofRunRefusals.CONTENT), "it holds three");
        Assert.That(Refused(await TakeAsync(await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, [rows[0], rows[0]]))), Is.EqualTo(ProofRunRefusals.CONTENT), "one of them twice");
        Assert.That((await TakeAsync(await m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, [rows[1], rows[0]]))).Answered, Is.EqualTo(2), "in another order");
    }

    [Test]
    public async Task AReferenceThatIsNotItsBlobsIsRefusedTest()
    {
        var answer = await m_run.CheckAsync(m_sent);
        foreach (var (change, reason) in new (Action<ProofResultBatchData>, string)[]
                 {
                     (reference => reference.Sha256 = new string('0', 64), ProofRunRefusals.UNREADABLE),
                     (reference => reference.Sha256 = reference.Sha256.ToUpperInvariant(), ProofRunRefusals.UNREADABLE),
                     (reference => reference.Sha256 = null!, ProofRunRefusals.UNREADABLE),
                     (reference => reference.SizeBytes++, ProofRunRefusals.UNREADABLE),
                     (reference => reference.SizeBytes = long.MaxValue, ProofRunRefusals.UNREADABLE),
                     (reference => reference.SizeBytes = -1, ProofRunRefusals.UNREADABLE),
                     (reference => reference.ResultsBlobId = Guid.Empty, ProofRunRefusals.UNREADABLE),
                     (reference => reference.ResultsBlobId = Guid.NewGuid(), ProofRunRefusals.UNREADABLE),
                     (reference => reference.ResultsBlobId = m_sent.EntriesBlobId, ProofRunRefusals.UNREADABLE),
                     (reference => reference.FaultMessage = "and yet", ProofRunRefusals.CONTENT),
                     (reference => reference.Degree = -1, ProofRunRefusals.CONTENT),
                     (reference => reference.Kills = -1, ProofRunRefusals.CONTENT),
                     (reference => reference.PeakBytes = -1, ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds = null, ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds!.Clear(), ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds!.RemoveAt(1), ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds![0] = Guid.NewGuid(), ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds![0] = Guid.Empty, ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds![0] = reference.ExportBlobIds[1], ProofRunRefusals.CONTENT),
                     (reference => reference.ExportBlobIds!.Add(Guid.NewGuid()), ProofRunRefusals.CONTENT),
                     (reference => reference.Ticket = null!, ProofRunRefusals.UNKNOWN_TICKET),
                     (reference => reference.Ticket = new string('a', 1 << 20), ProofRunRefusals.UNKNOWN_TICKET)
                 })
        {
            var changed = answer.Clone();
            change(changed);
            Assert.That(Refused(await TakeAsync(changed)), Is.EqualTo(reason), changed.ToString());
        }
    }

    [Test]
    public async Task AnAnswerNamesTheExportsOfItsRowsAndNoOtherTest()
    {
        // The first item was accepted and has its export; the second was not and has none.
        var made = Guid.Empty;
        var answer = await m_run.CheckAsync(m_sent, item =>
        {
            var row = ProofRunRows.Check(m_sent.Ticket, item, item.Index == 0 ? ProofResultWords.ACCEPTED : ProofResultWords.REJECTED);
            made = row.Export?.BlobId ?? made;
            return row;
        });
        Assert.That(answer.ExportBlobIds, Is.EqualTo(new[] { made }));
        Assert.That((await TakeAsync(answer)).Answered, Is.EqualTo(2));

        // As many names as there are rows, and one of them is nobody's: the reference is not of this blob.
        var strange = answer.Clone();
        strange.ExportBlobIds!.Add(Guid.NewGuid());
        Assert.That(Refused(await TakeAsync(strange)), Is.EqualTo(ProofRunRefusals.CONTENT));

        // Rows without an export are named none, in either form of it.
        foreach (var none in new[] { null, new List<Guid>() })
        {
            var rejected = await m_run.CheckAsync(m_sent, item => ProofRunRows.Check(m_sent.Ticket, item, ProofResultWords.REJECTED));
            rejected.ExportBlobIds = none;
            Assert.That((await TakeAsync(rejected)).Answered, Is.EqualTo(2));
        }
    }

    #endregion

    #region Tools

    private async Task<ProofLedgerSectionData> TakeAsync(ProofResultBatchData answer)
    {
        return (await m_run.IntakeAsync(ProofFanOut.ITEMS, [m_sent], [answer])).Section;
    }

    /// <summary>Why the one result was refused; empty when it was not.</summary>
    private static string Refused(ProofLedgerSectionData section)
    {
        return section.Rejected.SingleOrDefault()?.Name ?? "";
    }

    private static ProofResultBatchData Said(int rows, ProofResultBatchData answer)
    {
        answer.ResultCount = rows;
        return answer;
    }

    private Task<ProofResultBatchData> Changed(Action<ProofCheckRowData> change)
    {
        var rows = Rows(0, 0);
        change(rows[0]);
        return m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, rows);
    }

    /// <summary>An answer whose rows are longer by a number of bytes, by the names of the axioms they are refused for.</summary>
    private Task<ProofResultBatchData> Filled(int bytes)
    {
        return m_run.AnswerAsync(ProofPackageKind.Rows, m_sent.Ticket, Rows(bytes / 2, bytes - bytes / 2));
    }

    private async Task<ProofLedgerSectionData> TakeAsync(Task<ProofResultBatchData> answer)
    {
        return await TakeAsync(await answer);
    }

    private List<ProofCheckRowData> Rows(int first, int second)
    {
        return [.. ProofNodeRig.Items(2).Select(item =>
        {
            var row = ProofRunRows.Check(m_sent.Ticket, item, ProofResultWords.AXIOMS_REFUSED);
            row.Row.Axioms = Names(item.Index == 0 ? first : second);
            return row;
        })];
    }

    /// <summary>As many axioms that the sum of their bytes as they travel is a number more than those of 200 short ones.</summary>
    private static List<string> Names(int bytes)
    {
        const int NAMES = 200;
        return [.. Enumerable.Range(0, NAMES).Select(at => $"a{at:D4}" + new string('x', bytes / NAMES + (at < bytes % NAMES ? 1 : 0)))];
    }

    #endregion
}
