using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofItemSets;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet;

/// <summary>
/// A set as a stream of lines: line ends, blank lines and a byte order mark; the limits of a line, of the
/// set's items and of its size, each at its edge; the bytes a set is stated with and their SHA-256; and
/// that how the stream gives its bytes does not matter.
/// </summary>
[TestFixture]
public sealed class ProofItemSetLinesTests
{
    #region Constants

    private static readonly byte[] MARK = [0xEF, 0xBB, 0xBF];

    #endregion

    #region Line Tests

    [Test]
    public void BlankLinesAreNoRowsAndCountInTheNumberingTest()
    {
        var (rows, summary) = Read($"\n  \t \r\n{Line("a")}\r\n\r\n\n{Line("b")}\n{{\n   ");

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => (row.Line, row.Index, row.Id)), Is.EqualTo(new[] { (3, 0, "a"), (6, 1, "b"), (7, 2, "") }));
            Assert.That(rows[2].Refusal!.Row, Is.EqualTo(7));
            Assert.That((summary.Rows, summary.Accepted, summary.Refused, summary.Truncated), Is.EqualTo((3, 2, 1, false)));
        });
    }

    [TestCase("")]
    [TestCase("\n")]
    [TestCase(" \r\n\t\n")]
    public void ASetWithoutAnItemHasNoRowTest(string set)
    {
        var (rows, summary) = Read(set);

        Assert.That(rows, Is.Empty);
        Assert.That((summary.BytesRead, summary.BytesReadSha256), Is.EqualTo(((long)set.Length, Sha256(Encoding.UTF8.GetBytes(set)))));
    }

    [Test]
    public void AByteOrderMarkBeforeTheFirstLineIsNoPartOfItTest()
    {
        var line = Encoding.UTF8.GetBytes(Line("a"));

        Assert.Multiple(() =>
        {
            Assert.That(Read([.. MARK, .. line]).Rows.Single().IsAccepted, Is.True);
            Assert.That(Read([.. MARK, .. "\n"u8, .. line]).Rows.Single().Line, Is.EqualTo(2));
            Assert.That(Read([.. MARK]).Rows, Is.Empty);
            Assert.That(Read([.. MARK, .. MARK, .. line]).Rows.Single().IsAccepted, Is.False, "one mark, and only at the start");
            Assert.That(Read([.. line, .. "\n"u8, .. MARK, .. line]).Rows[1].Refusal!.Code, Is.EqualTo(ProofRunRefusals.ROW_MALFORMED));
            Assert.That(Read([.. MARK[..2]]).Rows.Single().Refusal!.Code, Is.EqualTo(ProofRunRefusals.ROW_MALFORMED), "a part of one is no mark");
        });
    }

    [Test]
    public void HowTheStreamGivesItsBytesDoesNotMatterTest()
    {
        var set = (byte[])[.. MARK, .. Encoding.UTF8.GetBytes($"{Line("a")}\r\n\n{Line("b", ",\"more\":1")}\n{{\r\n{Line("a")}\n{Line("c", solution: "by\r\n  simp")}")];
        var (expected, summary) = Read(set);

        for (var seed = 0; seed < 20; seed++)
        {
            using var stream = new ProofPiecesStream(set, seed, seed == 0 ? 1 : 97);
            using var reader = new ProofItemSetReader(stream, PROFILE);
            var rows = new List<ProofItemSetRow>();
            while (reader.TryRead(out var row))
                rows.Add(row);

            Same(rows, expected);
            Assert.That((reader.Summary.BytesRead, reader.Summary.BytesReadSha256), Is.EqualTo((summary.BytesRead, summary.BytesReadSha256)));
            Assert.That(stream.Closed, Is.False, "the stream is the caller's");
        }
    }

    [Test]
    public void TheSameSetGivesTheSameRowsEachTimeTest()
    {
        var set = Encoding.UTF8.GetBytes(string.Join('\n', Enumerable.Range(0, 200).Select(at => at % 7 == 0 ? Line($"i{at}", ",\"more\":1") : Line($"i{at % 150}", challenge: $"theorem foo{at % 5} : True := by sorry"))));

        Same(Read(set).Rows, Read(set).Rows);
    }

    #endregion

    #region Limit Tests

    [TestCase(0, "\n", true)]
    [TestCase(0, "\r\n", true)]
    [TestCase(0, "", true)]
    [TestCase(1, "\n", false)]
    [TestCase(1, "\r\n", false)]
    [TestCase(1, "", false)]
    [TestCase(200_000, "\n", false)]
    public void ALineHasAtMostItsBytesTest(int over, string end, bool accepted)
    {
        var line = Line("a");
        var set = line + new string(' ', ProofInputLimits.ITEM_LINE_BYTES - line.Length + over) + end + Line("b");
        var rows = Read(set).Rows;

        if (end.Length == 0)
        {
            Assert.That(rows.Single().Refusal?.Code, Is.EqualTo(ProofRunRefusals.ROW_MALFORMED).Or.EqualTo(ProofRunRefusals.ROW_TOO_LONG), "the next item runs into the line");
            rows = Read(set[..^Line("b").Length]).Rows;
            Assert.That(rows.Single().IsAccepted, Is.EqualTo(accepted));
            return;
        }

        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Refusal?.Code, accepted ? Is.Null : Is.EqualTo(ProofRunRefusals.ROW_TOO_LONG));
            Assert.That(rows[1].IsAccepted, Is.True, "a line that is too long is passed over, and the set goes on");
            Assert.That(rows[1].Line, Is.EqualTo(2));
        });
        if (!accepted)
            Assert.That(rows[0].Refusal!.Reason, Is.EqualTo("The line has more than the 16,777,216 bytes a line may have."));
    }

    [Test]
    public void TheItemBehindTheLastOneIsRefusedAndNothingIsReadBehindItTest()
    {
        var kept = $"{Line("a")}\n\n{Line("b", ",\"more\":1")}\n";
        var set = kept + $"{Line("c")}\n{Line("d")}\n";

        var (rows, summary) = Read(set, maxItems: 2);
        var (all, whole) = Read(set, maxItems: 4);
        var (blank, atTheEnd) = Read(kept + "\n  \n", maxItems: 2);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Refusal?.Code ?? ""), Is.EqualTo(new[] { "", ProofRunRefusals.FIELD_NOT_ALLOWED, ProofRunRefusals.TOO_MANY_ITEMS }), "a refused row is an item of the set too");
            Assert.That((rows[2].Line, rows[2].Index, rows[2].Id), Is.EqualTo((4, 2, "")), "nothing of the line was read");
            Assert.That(rows[2].Refusal!.Reason, Is.EqualTo("A set has at most 2 items; this one and what follows it were not read."));
            Assert.That(summary.Truncated, Is.True);
            Assert.That((summary.BytesRead, summary.BytesReadSha256), Is.EqualTo(((long)kept.Length, Sha256(Encoding.UTF8.GetBytes(kept)))), "the bytes before the row that crossed the limit");
            Assert.That((all.Count, whole.Truncated), Is.EqualTo((4, false)));
            Assert.That((blank.Count, atTheEnd.Truncated), Is.EqualTo((2, false)), "blank lines behind the last item are no items");
        });
    }

    [Test]
    public void TheLineThatPassesTheSetsSizeIsRefusedAndNothingIsReadBehindItTest()
    {
        var kept = $"{Line("a")}\n\n";
        var line = Line("b");
        var set = $"{kept}{line}\n{Line("c")}\n";

        var (rows, summary) = Read(set, maxBytes: kept.Length + line.Length);
        var (fits, whole) = Read(set, maxBytes: set.Length);
        var (oneLess, cut) = Read(set, maxBytes: set.Length - 1);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Refusal?.Code ?? ""), Is.EqualTo(new[] { "", ProofRunRefusals.SET_TOO_LARGE }), "the line end counts");
            Assert.That((rows[1].Line, rows[1].Index, rows[1].Id), Is.EqualTo((3, 1, "")));
            Assert.That(rows[1].Refusal!.Reason, Is.EqualTo($"A set has at most {kept.Length + line.Length} bytes; this line and what follows it were not read."));
            Assert.That((summary.BytesRead, summary.BytesReadSha256, summary.Truncated), Is.EqualTo(((long)kept.Length, Sha256(Encoding.UTF8.GetBytes(kept)), true)));
            Assert.That((fits.Count, whole.Truncated), Is.EqualTo((3, false)), "a set of exactly the size is whole");
            Assert.That((oneLess.Count, oneLess[2].Refusal?.Code, cut.Truncated), Is.EqualTo((3, ProofRunRefusals.SET_TOO_LARGE, true)));
        });
    }

    [Test]
    public void ASetOfASizeItMayHaveIsCutInsideALineThatIsTooLongTest()
    {
        var kept = $"{Line("a")}\n";
        var set = kept + new string('x', ProofInputLimits.ITEM_LINE_BYTES + 300_000) + $"\n{Line("b")}\n";

        foreach (var past in new[] { ProofInputLimits.ITEM_LINE_BYTES + 100_000, ProofInputLimits.ITEM_LINE_BYTES + 300_000 })
        {
            var (rows, summary) = Read(set, maxBytes: kept.Length + past);
            Assert.That(rows.Select(row => row.Refusal?.Code ?? ""), Is.EqualTo(new[] { "", ProofRunRefusals.SET_TOO_LARGE }));
            Assert.That(summary.BytesRead, Is.EqualTo(kept.Length), "the bytes of the line are no bytes of the part that was read");
        }

        Assert.That(Read(set).Rows.Select(row => row.Refusal?.Code ?? ""), Is.EqualTo(new[] { "", ProofRunRefusals.ROW_TOO_LONG, "" }), "its bytes are in the digest of the whole set");
    }

    [Test]
    public void TheStreamIsNotReadOnBehindALimitTest()
    {
        static IEnumerable<ReadOnlyMemory<byte>> Endless()
        {
            for (var at = 0; ; at++)
                yield return Encoding.UTF8.GetBytes(Line($"i{at}") + "\n");
        }

        using var stream = new ProofPiecesStream(Endless());
        using var reader = new ProofItemSetReader(stream, PROFILE, 1_000_000, ProofInputLimits.ITEMS);
        while (reader.TryRead(out _))
        {
        }

        Assert.That(reader.Summary.Truncated, Is.True);
        Assert.That(stream.BytesRead, Is.LessThan(1_000_000 + 200_000), "a buffer past the bound and no more");
    }

    [Test]
    public void TheSetsOwnLimitsAreTheContractsTest()
    {
        Assert.That((ProofInputLimits.ITEMS, ProofInputLimits.ITEM_LINE_BYTES, ProofInputLimits.ITEM_SET_BYTES), Is.EqualTo((1_000_000, 16 * 1024 * 1024, 4L * 1024 * 1024 * 1024)));
    }

    #endregion

    #region Reader Tests

    [Test]
    public void TheFirstHundredRefusalsAreKeptAndTheRestCountedTest()
    {
        var (rows, summary) = Read(string.Join('\n', Enumerable.Range(0, 250).Select(at => at % 2 == 0 ? "{" : Line($"i{at}", ",\"more\":1"))));

        Assert.Multiple(() =>
        {
            Assert.That(summary.Refused, Is.EqualTo(250));
            Assert.That(summary.RefusalCodes, Is.EquivalentTo(new Dictionary<string, int> { [ProofRunRefusals.ROW_MALFORMED] = 125, [ProofRunRefusals.FIELD_NOT_ALLOWED] = 125 }));
            Assert.That(summary.Refusals.Select(refusal => refusal.Row), Is.EqualTo(Enumerable.Range(1, ProofCheckPreflightData.MAX_REFUSALS)));
        });

        rows[0].Refusal!.Code = "changed";
        Assert.That(summary.Refusals[0].Code, Is.EqualTo(ProofRunRefusals.ROW_MALFORMED), "the summary's refusals are its own");
    }

    [Test]
    public void AStreamThatBreaksIsTheCallersTest()
    {
        using var stream = new ProofPiecesStream(Encoding.UTF8.GetBytes(Line("a") + "\n" + Line("b")), 1) { FailAt = 150 };
        using var reader = new ProofItemSetReader(stream, PROFILE);

        Assert.That(() =>
        {
            while (reader.TryRead(out _))
            {
            }
        }, Throws.InstanceOf<IOException>());
    }

    [Test]
    public void TheReaderIsGivenAStreamAndADigestTest()
    {
        using var stream = new MemoryStream();

        Assert.Multiple(() =>
        {
            Assert.That(() => new ProofItemSetReader(null!, PROFILE), Throws.ArgumentNullException);
            Assert.That(() => new ProofItemSetReader(stream, null!), Throws.ArgumentNullException);
            Assert.That(() => new ProofItemSetReader(stream, PROFILE[1..]), Throws.ArgumentException);
            Assert.That(() => new ProofItemSetReader(stream, PROFILE.ToUpperInvariant()), Throws.ArgumentException);
        });

        var reader = new ProofItemSetReader(stream, PROFILE);
        reader.Dispose();
        Assert.That(() => reader.TryRead(out _), Throws.InstanceOf<ObjectDisposedException>(), "a set that was not read to its end does not seem to have ended");
    }

    #endregion

    #region Tools

    private static void Same(List<ProofItemSetRow> rows, List<ProofItemSetRow> expected)
    {
        Assert.That(rows, Has.Count.EqualTo(expected.Count));
        for (var at = 0; at < rows.Count; at++)
        {
            var (row, other) = (rows[at], expected[at]);
            Assert.That((row.Line, row.Index, row.Id, row.Expected, row.Tags, row.Key), Is.EqualTo((other.Line, other.Index, other.Id, other.Expected, other.Tags, other.Key)));
            Assert.That(row.Item?.Is(other.Item!) ?? other.Item == null, Is.True);
            Assert.That(row.Refusal?.Is(other.Refusal!) ?? other.Refusal == null, Is.True);
        }
    }

    #endregion
}
