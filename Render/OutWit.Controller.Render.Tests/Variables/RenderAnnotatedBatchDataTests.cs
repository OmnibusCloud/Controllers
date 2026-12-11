using OutWit.Common.MemoryPack;
using OutWit.Common.NUnit;
using OutWit.Common.Utils;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Tests.Variables;

[TestFixture]
public sealed class RenderAnnotatedBatchDataTests
{
    #region Is Tests

    [Test]
    public void IsEqualTest()
    {
        var data = Create();
        Assert.That(data, Was.EqualTo(data.Clone()));
    }

    [Test]
    public void IsNotEqualForAnyMemberTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.SceneBlobId, Guid.NewGuid())));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.FirstFrame, 2)));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.LastFrame, 63)));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.TaskIndex, 1)));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.ImagesBlobId, Guid.NewGuid())));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.ImagesSha256, "b")));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.AnnotationsBlobId, Guid.NewGuid())));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.AnnotationsSha256, "c")));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.LabelDigest, "d")));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.Frames, 63)));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.Fault, RenderAnnotatedFault.BLENDER_FAILED)));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.BlenderVersion, "Blender 5.2.0")));
            Assert.That(Create(), Was.Not.EqualTo(Create().With(me => me.ReaderVersion, "TinyEXR.NET 1.4.0")));
        });
    }

    #endregion

    #region MemoryPack Tests

    [Test]
    public void MemoryPackRoundtripTest()
    {
        var data = Create();

        Assert.That(data.MemoryPackClone(), Was.EqualTo(data));
    }

    [Test]
    public void AFaultHasNoBlobsByDefaultTest()
    {
        var data = new RenderAnnotatedBatchData { Fault = RenderAnnotatedFault.DOWNLOAD_FAILED };

        Assert.Multiple(() =>
        {
            Assert.That(data.ImagesBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(data.AnnotationsBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(data.ImagesSha256, Is.Empty);
            Assert.That(data.LabelDigest, Is.Empty);
            Assert.That(data.MemoryPackClone(), Was.EqualTo(data));
        });
    }

    #endregion

    #region Words Tests

    [Test]
    public void TheWordsAreTheFormatsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RenderAnnotatedFault.All, Is.EqualTo(new[]
            {
                "download_failed", "blender_failed", "index_missing", "exr_unreadable", "archive_too_large", "annotations_too_large", "upload_failed"
            }));
            Assert.That(RenderAnnotationStatus.All, Is.EqualTo(new[]
            {
                "ok", "size_mismatch", "index_not_integral", "index_out_of_range", "image_invalid", "labels_too_large"
            }));
        });
    }

    #endregion

    #region Tools

    private static RenderAnnotatedBatchData Create()
    {
        return new RenderAnnotatedBatchData
        {
            SceneBlobId = Guid.Parse("11111111-2222-3333-4444-555555555555"),
            FirstFrame = 1,
            LastFrame = 64,
            TaskIndex = 0,
            ImagesBlobId = Guid.Parse("66666666-7777-8888-9999-000000000000"),
            ImagesSha256 = new string('a', 64),
            AnnotationsBlobId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
            AnnotationsSha256 = new string('e', 64),
            LabelDigest = new string('f', 64),
            Frames = 64,
            Fault = string.Empty,
            BlenderVersion = "Blender 5.1.0",
            ReaderVersion = "TinyEXR.NET 1.3.0"
        };
    }

    #endregion
}
