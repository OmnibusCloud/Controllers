using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The chunk filter of the archive's PNGs: what Blender's File Output node writes keeps IHDR, IDAT, IEND and
/// the colour description, and loses the rest (eXIf, oFFs, text, times, named profiles); the kept chunks are
/// copied byte for byte. A PNG that is not a well-formed non-interlaced 8-bit RGB PNG is image_invalid; one of
/// another size than the task is size_mismatch.
/// </summary>
[TestFixture]
public sealed class RenderPngFilterTests
{
    #region Filter Tests

    [Test]
    public void BlenderChunksAreFilteredToTheKeepListTest()
    {
        var png = RenderTestPng.Build(16, 8, before: RenderTestPng.BLENDER_CHUNKS);
        var image = RenderPngFilter.Filter(png, 16, 8);

        Assert.Multiple(() =>
        {
            Assert.That(image.Status, Is.EqualTo(RenderAnnotationStatus.OK));
            Assert.That(RenderTestPng.ChunkTypes(image.Bytes!), Is.EqualTo(new[] { "IHDR", "sRGB", "gAMA", "cHRM", "pHYs", "IDAT", "IEND" }));
            Assert.That(image.Dropped, Is.EqualTo(new[] { "eXIf", "oFFs" }));
        });
    }

    [Test]
    public void TextTimesAndProfilesAreDroppedTest()
    {
        var png = RenderTestPng.Build(16, 8, before: ["iCCP", "tEXt", "tIME"], after: ["iTXt", "zzZz"]);
        var image = RenderPngFilter.Filter(png, 16, 8);

        Assert.Multiple(() =>
        {
            Assert.That(image.Status, Is.EqualTo(RenderAnnotationStatus.OK));
            Assert.That(RenderTestPng.ChunkTypes(image.Bytes!), Is.EqualTo(new[] { "IHDR", "IDAT", "IEND" }));
            Assert.That(image.Dropped, Is.EqualTo(new[] { "iCCP", "tEXt", "tIME", "iTXt", "zzZz" }));
            Assert.That(System.Text.Encoding.Latin1.GetString(image.Bytes!), Does.Not.Contain("/work/").And.Not.Contain("machine"));
        });
    }

    [Test]
    public void KeptChunksAreCopiedByteForByteTest()
    {
        var plain = RenderTestPng.Build(16, 8, before: ["sRGB", "pHYs"]);
        var image = RenderPngFilter.Filter(RenderTestPng.Build(16, 8, before: ["sRGB", "tEXt", "pHYs", "eXIf"]), 16, 8);

        Assert.That(image.Bytes, Is.EqualTo(plain), "the same file as one written without the dropped chunks");
    }

    [Test]
    public void TheFilterIsDeterministicTest()
    {
        var png = RenderTestPng.Build(16, 8, before: RenderTestPng.BLENDER_CHUNKS);

        Assert.That(RenderPngFilter.Filter(png, 16, 8).Bytes, Is.EqualTo(RenderPngFilter.Filter(png.ToArray(), 16, 8).Bytes));
    }

    #endregion

    #region Status Tests

    [Test]
    public void AnotherSizeIsSizeMismatchTest()
    {
        Assert.That(RenderPngFilter.Filter(RenderTestPng.Build(16, 8), 16, 9).Status, Is.EqualTo(RenderAnnotationStatus.SIZE_MISMATCH));
    }

    [TestCase((byte)16, (byte)2, (byte)0)]
    [TestCase((byte)8, (byte)6, (byte)0)]
    [TestCase((byte)8, (byte)0, (byte)0)]
    [TestCase((byte)8, (byte)2, (byte)1)]
    public void AnythingButNonInterlacedEightBitRgbIsInvalidTest(byte depth, byte colorType, byte interlace)
    {
        var png = RenderTestPng.Build(16, 8, depth: depth, colorType: colorType, interlace: interlace);

        Assert.That(RenderPngFilter.Filter(png, 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID));
        Assert.That(RenderPngFilter.Filter(png, 16, 8).Damaged, Is.False, "a whole file of another format: every render gives it again");
    }

    [Test]
    public void ADamagedFileIsInvalidTest()
    {
        var png = RenderTestPng.Build(16, 8, before: ["sRGB"]);
        var badCrc = png.ToArray();
        badCrc[^20] ^= 0x01;
        var noEnd = png[..^12];
        var trailing = png.Concat(new byte[] { 0, 1, 2 }).ToArray();
        var notPng = png.ToArray();
        notPng[1] = (byte)'X';

        Assert.Multiple(() =>
        {
            Assert.That(RenderPngFilter.Filter(badCrc, 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID), "a chunk's CRC");
            Assert.That(RenderPngFilter.Filter(noEnd, 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID), "no IEND");
            Assert.That(RenderPngFilter.Filter(trailing, 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID), "bytes after IEND");
            Assert.That(RenderPngFilter.Filter(notPng, 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID), "no signature");
            Assert.That(RenderPngFilter.Filter([], 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID), "empty");
            foreach (var damaged in new[] { badCrc, noEnd, trailing, notPng, [] })
                Assert.That(RenderPngFilter.Filter(damaged, 16, 8).Damaged, Is.True);
        });
    }

    [Test]
    public void AnUnknownCriticalChunkIsInvalidTest()
    {
        var png = RenderTestPng.Build(16, 8, before: ["ZZZZ"]);

        Assert.That(RenderPngFilter.Filter(png, 16, 8).Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID));
    }

    [Test]
    public void APaletteBesideRgbIsDroppedTest()
    {
        var png = RenderTestPng.Build(16, 8, before: ["PLTE"]);
        var image = RenderPngFilter.Filter(png, 16, 8);

        Assert.Multiple(() =>
        {
            Assert.That(image.Status, Is.EqualTo(RenderAnnotationStatus.OK));
            Assert.That(image.Dropped, Is.EqualTo(new[] { "PLTE" }));
        });
    }

    [Test]
    public void TheCrcIsIsoHdlcTest()
    {
        Assert.That(RenderCrc32.Compute("123456789"u8), Is.EqualTo(0xCBF43926u));
    }

    #endregion
}
