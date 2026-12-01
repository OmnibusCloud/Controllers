using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;
using ZstdSharp;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The pre-check of an export read from its zstd form: the same verdict as for the plain bytes,
/// with the digests of both forms; a compressed form that cannot be decompressed to its end is
/// the refusal <c>compression_invalid</c> and never an exception; and nothing past a ceiling is
/// read.
/// </summary>
[TestFixture]
public sealed class ProofExportZstdTests
{
    #region Constants

    private const int SEED = 20261202;
    private const int ROUNDS = 3_000;

    /// <summary>The compressed bytes a zstd decoder takes at a time: a block of 128 KiB and its header.</summary>
    private const int DECODER_BLOCK = 128 * 1024 + 3;

    // Where a zstd frame says how large a window it needs: after the four bytes of the magic
    // number comes the frame descriptor, and after it, unless the frame is one segment, the
    // window descriptor, whose upper five bits are the window's power of two less ten.
    private const int FRAME_DESCRIPTOR = 4;
    private const int WINDOW_DESCRIPTOR = 5;
    private const int SINGLE_SEGMENT = 0x20;
    private const int LEAST_WINDOW_LOG = 10;
    private const int WINDOW_EXPONENT_SHIFT = 3;

    #endregion

    #region Verdict Tests

    [TestCase(1)]
    [TestCase(3)]
    [TestCase(19)]
    public void ACompressedExportGetsTheVerdictOfThePlainOneWithBothDigestsTest(int level)
    {
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();
        var blob = Compress(bytes, level);
        var expectations = ProofExportRuns.Expect(bytes, [.. ProofExportSample.THEOREMS]);

        var plain = ProofExportPrecheck.Check(new MemoryStream(bytes), expectations);
        var compressed = ProofExportZstd.Check(new ProofPiecesStream(blob, seed: level), expectations);

        ProofExportRuns.Hold(compressed);
        Assert.Multiple(() =>
        {
            Assert.That(compressed.IsAccepted, Is.True, compressed.Reason);
            Assert.That(compressed.BlobSha256, Is.EqualTo(ProofExportRuns.Sha256(blob)));
            Assert.That(compressed.BlobBytes, Is.EqualTo(blob.Length));
            Assert.That(compressed.Sha256, Is.EqualTo(ProofExportRuns.Sha256(bytes)));
            Assert.That(compressed.Bytes, Is.EqualTo(bytes.Length));

            var same = compressed.Clone();
            same.BlobSha256 = "";
            same.BlobBytes = 0;
            Assert.That(same.Is(plain), Is.True, "but for the compressed form's digest, the verdict is the plain one's");
        });
    }

    [Test]
    public void ARefusedCompressedExportStillGivesTheDigestOfItsCompressedFormTest()
    {
        // A refusal on the third line of an export of many: the rest is not decompressed, and the
        // compressed form is read on, so that a damaged transfer can be told from a refused export.
        var export = new ProofExportBuilder();
        export.Lines.Add("{\"in\":1,\"str\":{\"pre\":0,\"str\":\"a\"}}");
        export.Lines.Add("{\"widget\":1}");
        for (var index = 0; index < 60_000; index++)
            export.Lines.Add($"{{\"bvar\":{index},\"ie\":{index}}}");
        var bytes = export.ToBytes();
        var blob = Compress(bytes, 3);

        var verdict = ProofExportZstd.Check(new MemoryStream(blob), ProofExportRuns.Expect(bytes));

        ProofExportRuns.Hold(verdict);
        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, 3);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.BlobSha256, Is.EqualTo(ProofExportRuns.Sha256(blob)));
            Assert.That(verdict.BlobBytes, Is.EqualTo(blob.Length));
            Assert.That(verdict.Sha256, Is.Empty, "the export itself was not read to its end");
            Assert.That(verdict.Bytes, Is.Zero);
        });
    }

    [Test]
    public void SeveralFramesAreOneExportTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var half = bytes.Length / 2;
        byte[] blob = [.. Compress(bytes[..half], 3), .. Compress(bytes[half..], 9)];

        var verdict = ProofExportZstd.Check(new MemoryStream(blob), ProofExportRuns.Expect(bytes));

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.Sha256, Is.EqualTo(ProofExportRuns.Sha256(bytes)));
    }

    #endregion

    #region Damage Tests

    [Test]
    public void BytesThatAreNoZstdAreRefusedAsNoCompressedFormTest()
    {
        // A well-formed export, not compressed, given to the entry for a compressed one.
        var bytes = ProofExportSample.Base().Export.ToBytes();

        var plain = ProofExportZstd.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes));
        var look = ProofExportZstd.ReadMeta(new MemoryStream(bytes), ProofExportRuns.Expect(bytes));

        ProofExportRuns.Hold(plain);
        ProofExportRuns.Refused(plain, ProofExportCodes.COMPRESSION_INVALID, 0);
        Assert.Multiple(() =>
        {
            Assert.That(plain.BlobSha256, Is.EqualTo(ProofExportRuns.Sha256(bytes)), "the bytes given are still counted and hashed");
            Assert.That(plain.Sha256, Is.Empty);
            Assert.That(look.Verdict, Is.EqualTo(ProofExportCodes.COMPRESSION_INVALID));
            Assert.That(look.Reason, Is.EqualTo(plain.Reason));
            Assert.That(look.Exporter, Is.Empty);
        });
        ProofExportRuns.HoldReason(look.Reason);
    }

    [Test]
    public void NoBytesAtAllAreAnEmptyExportTest()
    {
        // Nothing to decompress is nothing damaged: the export is empty, as a plain one of no bytes is.
        var empty = ProofExportZstd.Check(new MemoryStream(), new ProofExportExpectations());
        var look = ProofExportZstd.ReadMeta(new MemoryStream(), new ProofExportExpectations());

        ProofExportRuns.Hold(empty);
        ProofExportRuns.Refused(empty, ProofExportCodes.META_INVALID, 0);
        Assert.That(look.Verdict, Is.EqualTo(ProofExportCodes.META_INVALID));
    }

    [Test]
    public void ACompressedFormCutShortIsRefusedWhereverItIsCutTest()
    {
        // Cut inside the frame: the decoder knows the frame has not ended. An export that seems
        // to end early must never pass for a shorter one.
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();
        var blob = Compress(bytes, 3);
        var expectations = ProofExportRuns.Expect(bytes);

        var lengths = Enumerable.Range(1, 12).Concat(Enumerable.Range(1, 97).Select(step => step * blob.Length / 98)).Distinct().ToList();

        Assert.Multiple(() =>
        {
            foreach (var length in lengths)
            {
                var verdict = ProofExportZstd.Check(new MemoryStream(blob[..length]), expectations);
                var look = ProofExportZstd.ReadMeta(new MemoryStream(blob[..length]), expectations);

                ProofExportRuns.Hold(verdict);
                Assert.That(verdict.Verdict, Is.EqualTo(ProofExportCodes.COMPRESSION_INVALID), $"cut at {length} of {blob.Length}");
                Assert.That(verdict.Line, Is.Zero);
                Assert.That(verdict.BlobBytes, Is.EqualTo(length));
                Assert.That(look.Verdict, Is.EqualTo(ProofExportCodes.COMPRESSION_INVALID), $"the look, cut at {length}");
            }
        });
    }

    [Test]
    public void AnExportCutInsideALaterFrameIsNotAShorterExportTest()
    {
        // Two frames: the first holds whole lines and is, alone, a well-formed export. Cut inside
        // the second, the decoder has handed out every line of the first before it finds the cut:
        // what was read is well formed, and still it is not the export.
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();
        var first = System.Text.Encoding.UTF8.GetBytes(string.Concat(export.Lines.Take(60).Select(line => line + "\n")));
        var second = bytes[first.Length..];
        byte[] whole = [.. Compress(first, 3), .. Compress(second, 3)];
        var cut = whole[..^7];
        var expectations = ProofExportRuns.Expect(bytes);

        var alone = ProofExportZstd.Check(new MemoryStream(Compress(first, 3)), expectations);
        var both = ProofExportZstd.Check(new MemoryStream(whole), expectations);
        var refused = ProofExportZstd.Check(new MemoryStream(cut), expectations);
        var look = ProofExportZstd.ReadMeta(new MemoryStream(cut), expectations);

        ProofExportRuns.Accepted(alone);
        ProofExportRuns.Accepted(both);
        ProofExportRuns.Hold(refused);
        ProofExportRuns.Refused(refused, ProofExportCodes.COMPRESSION_INVALID, 0);
        Assert.Multiple(() =>
        {
            Assert.That(refused.Sha256, Is.Empty, "the export was not read to its end");
            Assert.That(refused.BlobSha256, Is.EqualTo(ProofExportRuns.Sha256(cut)));
            Assert.That(look.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED), "the look is at the first line, and says nothing of what comes after it");
        });
    }

    [Test]
    public void BytesAfterTheLastFrameAreRefusedTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        byte[] blob = [.. Compress(bytes, 3), .. "not a frame"u8];

        var verdict = ProofExportZstd.Check(new MemoryStream(blob), ProofExportRuns.Expect(bytes));

        ProofExportRuns.Hold(verdict);
        ProofExportRuns.Refused(verdict, ProofExportCodes.COMPRESSION_INVALID, 0);
        Assert.That(verdict.Sha256, Is.Empty);
    }

    [Test]
    public void AWindowAboveTheLimitIsRefusedTest()
    {
        // A frame says in its header how large a window its decoder must hold. The same frame
        // with the header's window written as 2^27 bytes (the limit) and as 2^28.
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var within = Streamed(bytes);
        var above = Streamed(bytes);
        Assert.That(within[FRAME_DESCRIPTOR] & SINGLE_SEGMENT, Is.Zero, "the frame has a window descriptor");
        within[WINDOW_DESCRIPTOR] = (byte)((ProofExportLimits.ZSTD_WINDOW_LOG - LEAST_WINDOW_LOG) << WINDOW_EXPONENT_SHIFT);
        above[WINDOW_DESCRIPTOR] = (byte)((ProofExportLimits.ZSTD_WINDOW_LOG + 1 - LEAST_WINDOW_LOG) << WINDOW_EXPONENT_SHIFT);

        var taken = ProofExportZstd.Check(new MemoryStream(within), ProofExportRuns.Expect(bytes));
        var refused = ProofExportZstd.Check(new MemoryStream(above), ProofExportRuns.Expect(bytes));

        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Hold(refused);
        ProofExportRuns.Refused(refused, ProofExportCodes.COMPRESSION_INVALID, 0);
        Assert.That(refused.Reason, Does.Contain("2^27"));
    }

    [Test]
    public void ADamagedCompressedFormIsAVerdictAndNeverAnExceptionTest()
    {
        var random = new Random(SEED);
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var blob = Compress(bytes, 3);
        var expectations = ProofExportRuns.Expect(bytes, [.. ProofExportSample.THEOREMS]);
        var codes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var accepted = 0;

        for (var round = 0; round < ROUNDS; round++)
        {
            var damaged = ProofExportMutations.Damage(blob, random);
            var verdict = ProofExportZstd.Check(new MemoryStream(damaged), expectations);
            var again = ProofExportZstd.Check(new ProofPiecesStream(damaged, seed: round), expectations);

            ProofExportRuns.Hold(verdict);
            if (!again.Is(verdict))
                Assert.Fail($"round {round}: the same bytes in other pieces gave another verdict: {verdict} / {again}");

            if (verdict.BlobBytes != damaged.Length || verdict.BlobSha256 != ProofExportRuns.Sha256(damaged))
                Assert.Fail($"round {round}: the compressed form was not read to its end: {verdict}");

            if (verdict.IsAccepted)
                accepted++;
            else
                codes[verdict.Verdict] = codes.GetValueOrDefault(verdict.Verdict) + 1;
        }

        TestContext.Out.WriteLine($"{ROUNDS} rounds: {accepted} accepted, {string.Join(", ", codes.Select(code => $"{code.Key} {code.Value}"))}");
        Assert.Multiple(() =>
        {
            // The one code no plain export can reach is reached here, and it is what damage mostly is.
            Assert.That(codes.GetValueOrDefault(ProofExportCodes.COMPRESSION_INVALID), Is.GreaterThan(ROUNDS / 2));
            Assert.That(accepted, Is.LessThan(ROUNDS / 2));
        });
    }

    #endregion

    #region Ceiling Tests

    [Test]
    public void ACompressedFormLargerThanStatedIsRefusedAndNotReadOnTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var blob = Compress(bytes, 3);
        var stated = new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = ProofExportBuilder.GITHASH, Bytes = bytes.Length, BlobBytes = blob.Length };
        var understated = new ProofExportExpectations { Lean = ProofExportBuilder.LEAN, LeanGithash = ProofExportBuilder.GITHASH, Bytes = bytes.Length, BlobBytes = blob.Length - 1 };
        var stream = new ProofPiecesStream(blob, seed: 2);

        var taken = ProofExportZstd.Check(new MemoryStream(blob), stated);
        var refused = ProofExportZstd.Check(stream, understated);

        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Hold(refused);
        ProofExportRuns.Refused(refused, ProofExportCodes.TOO_LARGE, 0);
        Assert.Multiple(() =>
        {
            Assert.That(refused.BlobSha256, Is.Empty, "the compressed form was not read to its end");
            Assert.That(refused.BlobBytes, Is.Zero);
            Assert.That(stream.BytesRead, Is.EqualTo(blob.Length), "one byte past the ceiling, to know that there is one");
        });
    }

    [Test]
    public void ASmallCompressedFormOfAHugeExportIsStoppedAtTheExportsCeilingTest()
    {
        // A string literal of twelve mebibytes of one letter compresses to a few kilobytes: the
        // ceiling is on what comes out of the decoder, and no more than the ceiling comes out.
        const int ceiling = 1024 * 1024;
        var meta = System.Text.Encoding.UTF8.GetBytes(ProofExportBuilder.Meta() + "\n");
        byte[] bytes = [.. meta, .. "{\"ie\":0,\"strVal\":\""u8, .. Enumerable.Repeat((byte)'x', 12 * ceiling), .. "\"}\n"u8];
        var blob = Compress(bytes, 3);
        var limits = new ProofExportLimits { MaxBytes = ceiling };

        var before = GC.GetAllocatedBytesForCurrentThread();
        var refused = ProofExportZstd.Check(new MemoryStream(blob), new ProofExportExpectations { Bytes = ceiling }, limits);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var taken = ProofExportZstd.Check(new MemoryStream(blob), new ProofExportExpectations { Bytes = bytes.Length });

        ProofExportRuns.Hold(refused);
        ProofExportRuns.Refused(refused, ProofExportCodes.TOO_LARGE, 0);
        ProofExportRuns.Accepted(taken);
        Assert.Multiple(() =>
        {
            Assert.That(blob.Length, Is.LessThan(64 * 1024));
            Assert.That(refused.Sha256, Is.Empty);
            Assert.That(refused.BlobSha256, Is.EqualTo(ProofExportRuns.Sha256(blob)), "the compressed form itself is within its ceiling, and is read to its end");
            Assert.That(allocated, Is.LessThan(16L * ceiling), "the line buffer up to the ceiling and the table of an export of that size");
        });
    }

    [Test]
    public void TheLookAtACompressedExportReadsItsStartOnlyTest()
    {
        var export = new ProofExportBuilder();
        for (var index = 0; index < 1_000_000; index++)
            export.Lines.Add($"{{\"bvar\":{index},\"ie\":{index}}}");
        var bytes = export.ToBytes();
        var blob = Compress(bytes, 3);
        var stream = new ProofPiecesStream(blob, seed: 3);

        var meta = ProofExportZstd.ReadMeta(stream, ProofExportRuns.Expect(bytes));

        TestContext.Out.WriteLine($"{stream.BytesRead} of {blob.Length} compressed bytes read");
        Assert.Multiple(() =>
        {
            Assert.That(meta.IsAccepted, Is.True, meta.Reason);
            Assert.That(meta.Lean, Is.EqualTo(ProofExportBuilder.LEAN));
            Assert.That(blob.Length, Is.GreaterThan(4 * DECODER_BLOCK));
            Assert.That(stream.BytesRead, Is.LessThanOrEqualTo(DECODER_BLOCK), "the look stops after the first block the decoder takes");
            Assert.That(stream.Closed, Is.False);
        });
    }

    #endregion

    #region Tools

    /// <summary>Compresses bytes into one frame of a known size.</summary>
    internal static byte[] Compress(byte[] bytes, int level)
    {
        using var compressor = new Compressor(level);
        return compressor.Wrap(bytes).ToArray();
    }

    /// <summary>Compresses bytes as a stream of unknown length: a frame with a window descriptor.</summary>
    private static byte[] Streamed(byte[] bytes)
    {
        using var output = new MemoryStream();
        using (var stream = new CompressionStream(output, 3))
            stream.Write(bytes);

        return output.ToArray();
    }

    #endregion
}
