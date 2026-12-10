using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

[TestFixture]
public sealed class RenderOutputSignatureTests
{
    #region Constants

    /// <summary>OpenEXR magic 20000630 and version 2 with the multipart bit (0x1000): what Blender 5.1 writes.</summary>
    public static readonly byte[] EXR_MULTIPART_HEAD = [0x76, 0x2F, 0x31, 0x01, 0x02, 0x10, 0x00, 0x00, 0x63, 0x68, 0x61, 0x6E];

    /// <summary>OpenEXR magic and version 2, no flags: a single-part scanline file.</summary>
    public static readonly byte[] EXR_SINGLE_PART_HEAD = [0x76, 0x2F, 0x31, 0x01, 0x02, 0x00, 0x00, 0x00, 0x63, 0x68, 0x61, 0x6E];

    public static readonly byte[] PNG_HEAD = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];

    #endregion

    #region Describe Tests

    [Test]
    public void MultipartExrIsToldApartTest()
    {
        Assert.That(RenderOutputSignature.IsOpenExr(EXR_MULTIPART_HEAD), Is.True);
        Assert.That(RenderOutputSignature.IsMultipartOpenExr(EXR_MULTIPART_HEAD), Is.True);
        Assert.That(RenderOutputSignature.Describe(EXR_MULTIPART_HEAD), Is.EqualTo(RenderOutputSignature.OPEN_EXR_MULTIPART));
    }

    [Test]
    public void SinglePartExrIsNotMultipartTest()
    {
        Assert.That(RenderOutputSignature.IsOpenExr(EXR_SINGLE_PART_HEAD), Is.True);
        Assert.That(RenderOutputSignature.IsMultipartOpenExr(EXR_SINGLE_PART_HEAD), Is.False);
        Assert.That(RenderOutputSignature.Describe(EXR_SINGLE_PART_HEAD), Is.EqualTo(RenderOutputSignature.OPEN_EXR_SINGLE_PART));
    }

    [Test]
    public void OtherFormatsAreNamedTest()
    {
        Assert.That(RenderOutputSignature.Describe(PNG_HEAD), Is.EqualTo(RenderOutputSignature.PNG));
        Assert.That(RenderOutputSignature.Describe([0xFF, 0xD8, 0xFF, 0xE0]), Is.EqualTo(RenderOutputSignature.JPEG));
        Assert.That(RenderOutputSignature.Describe([0x49, 0x49, 0x2A, 0x00]), Is.EqualTo(RenderOutputSignature.TIFF));
        Assert.That(RenderOutputSignature.Describe([0x4D, 0x4D, 0x00, 0x2A]), Is.EqualTo(RenderOutputSignature.TIFF));
        Assert.That(RenderOutputSignature.Describe("RIFF\0\0\0\0WEBP"u8.ToArray()), Is.EqualTo(RenderOutputSignature.WEBP));
        Assert.That(RenderOutputSignature.IsOpenExr(PNG_HEAD), Is.False);
        Assert.That(RenderOutputSignature.IsMultipartOpenExr(PNG_HEAD), Is.False);
    }

    [Test]
    public void ShortOrEmptyHeadsAreUnknownTest()
    {
        Assert.That(RenderOutputSignature.Describe([]), Is.EqualTo(RenderOutputSignature.UNKNOWN));
        Assert.That(RenderOutputSignature.Describe([0x76, 0x2F]), Is.EqualTo(RenderOutputSignature.UNKNOWN));
        Assert.That(RenderOutputSignature.IsMultipartOpenExr([0x76, 0x2F, 0x31, 0x01]), Is.False);
    }

    #endregion

    #region Read Tests

    [Test]
    public async Task ReadHeadReadsTheFirstBytesTest()
    {
        var path = Path.Combine(Path.GetTempPath(), $"outwit_signature_{Guid.NewGuid():N}.bin");
        try
        {
            await File.WriteAllBytesAsync(path, [.. EXR_MULTIPART_HEAD, 1, 2, 3, 4]);
            Assert.That(await RenderOutputSignature.ReadHeadAsync(path), Is.EqualTo(EXR_MULTIPART_HEAD));

            await File.WriteAllBytesAsync(path, [0x89, 0x50]);
            Assert.That(await RenderOutputSignature.ReadHeadAsync(path), Is.EqualTo(new byte[] { 0x89, 0x50 }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    #endregion
}
