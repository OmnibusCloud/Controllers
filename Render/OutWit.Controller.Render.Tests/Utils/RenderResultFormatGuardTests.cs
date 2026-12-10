using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

[TestFixture]
public sealed class RenderResultFormatGuardTests
{
    #region Fields

    private string m_testDir = null!;

    private RenderTestBlobService m_blobService = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        m_testDir = Path.Combine(Path.GetTempPath(), $"outwit_render_format_guard_{Guid.NewGuid():N}");
        m_blobService = new RenderTestBlobService(Path.Combine(m_testDir, "blobs"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_testDir))
            Directory.Delete(m_testDir, recursive: true);
    }

    #endregion

    #region Guard Tests

    [Test]
    public async Task MultipartExrFirstResultPassesTest()
    {
        var results = new[] { Result(0, RenderOutputSignatureTests.EXR_MULTIPART_HEAD), Result(1, RenderOutputSignatureTests.EXR_MULTIPART_HEAD) };

        await RenderResultFormatGuard.EnsureAsync(m_blobService, results, MultiLayer(), "Render.Collect");
    }

    [Test]
    public void PngFirstResultOfAMultiLayerJobIsRefusedTest()
    {
        // Out of order on purpose: the first result is the lowest task index, not the first in the list.
        var results = new[] { Result(7, RenderOutputSignatureTests.EXR_MULTIPART_HEAD), Result(3, RenderOutputSignatureTests.PNG_HEAD) };

        var error = Assert.ThrowsAsync<InvalidOperationException>(
            () => RenderResultFormatGuard.EnsureAsync(m_blobService, results, MultiLayer(), "Render.Collect"));

        Assert.That(error!.Message, Does.StartWith("Render.Collect: the result of task 3 is PNG"));
        Assert.That(error.Message, Does.Contain("older than 1.24.0"));
    }

    [Test]
    public void SinglePartExrFirstResultOfAMultiLayerJobIsRefusedTest()
    {
        var results = new[] { Result(2, RenderOutputSignatureTests.EXR_SINGLE_PART_HEAD) };

        var error = Assert.ThrowsAsync<InvalidOperationException>(
            () => RenderResultFormatGuard.EnsureAsync(m_blobService, results, MultiLayer(), "Render.CollectStill"));

        Assert.That(error!.Message, Does.Contain("task 2 is " + RenderOutputSignature.OPEN_EXR_SINGLE_PART));
        Assert.That(error.Message, Does.Contain("did not write a multipart"));
    }

    [Test]
    public async Task OnlyTheFirstResultIsReadTest()
    {
        // The other results are blob ids the blob service does not know: reading one would throw.
        var results = new[]
        {
            new RenderResultData { Index = 5, ImageBlobId = Guid.NewGuid() },
            Result(0, RenderOutputSignatureTests.EXR_MULTIPART_HEAD),
            new RenderResultData { Index = 1, ImageBlobId = Guid.NewGuid() }
        };

        await RenderResultFormatGuard.EnsureAsync(m_blobService, results, MultiLayer(), "Render.Collect");
    }

    [Test]
    public async Task NoResultsAreNothingToReadTest()
    {
        await RenderResultFormatGuard.EnsureAsync(m_blobService, [], MultiLayer(), "Render.Collect");
    }

    [TestCase(RenderFormat.PNG)]
    [TestCase(RenderFormat.EXR)]
    [TestCase(RenderFormat.JPEG)]
    public async Task OtherFormatsAreNotReadTest(RenderFormat format)
    {
        // Blob ids the blob service does not know: reading one would throw.
        var results = new[] { new RenderResultData { Index = 0, ImageBlobId = Guid.NewGuid() } };

        await RenderResultFormatGuard.EnsureAsync(m_blobService, results, new RenderOptionsData { Format = format }, "Render.Collect");
        await RenderResultFormatGuard.EnsureAsync(m_blobService, results, null, "Render.Collect");
    }

    #endregion

    #region Tools

    private RenderResultData Result(int index, byte[] head)
    {
        var path = Path.Combine(m_testDir, $"result_{index}.bin");
        File.WriteAllBytes(path, [.. head, 0, 0, 0, 0]);
        return new RenderResultData { Index = index, ImageBlobId = m_blobService.RegisterExistingFile(path) };
    }

    private static RenderOptionsData MultiLayer()
    {
        return new RenderOptionsData { Format = RenderFormat.EXRMultiLayer, Engine = RenderEngine.Cycles, PassObjectIndex = true };
    }

    #endregion
}
