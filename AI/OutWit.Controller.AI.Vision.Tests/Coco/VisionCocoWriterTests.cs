using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Coco;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Coco;

/// <summary>
/// The COCO file of a shard: standard COCO <c>instances</c> over the shard's own images, an image a
/// frame (its id the frame, its file the archive's entry), an annotation an object (its id frame ×
/// 65,536 + <c>pass_index</c>, its class from the manifest, its integer box, its area, its compressed
/// RLE as the row has it, <c>iscrowd</c> 0, its <c>pass_index</c>), the manifest's classes. Rows that
/// are not the dataset's are refused before a byte is written. The files these tests write go to the
/// build server's Python step, which loads each in pycocotools and round-trips every mask.
/// </summary>
[TestFixture]
public sealed class VisionCocoWriterTests
{
    #region Constants

    private static readonly DateOnly COMPLETED = new(2026, 12, 11);

    #endregion

    #region Writing Tests

    [Test]
    public void AShardIsStandardCocoInstancesTest()
    {
        var rows = VisionGoldenFrames.Rows(1, 4);
        var coco = VisionCocoWriter.Write(VisionGoldenFrames.Manifest(), rows, "1.0.0", COMPLETED);
        Write("synthetic.json", coco, rows);

        using var document = JsonDocument.Parse(coco);
        var root = document.RootElement;
        var annotations = root.GetProperty("annotations").EnumerateArray().ToList();
        var first = annotations[0];

        Assert.Multiple(() =>
        {
            Assert.That(root.EnumerateObject().Select(member => member.Name), Is.EqualTo(new[] { "info", "licenses", "images", "annotations", "categories" }));
            Assert.That(root.GetProperty("info").GetProperty("version").GetString(), Is.EqualTo("1"));
            Assert.That(root.GetProperty("info").GetProperty("date_created").GetString(), Is.EqualTo("2026-12-11"));
            Assert.That(root.GetProperty("info").GetProperty("contributor").GetString(), Is.EqualTo("OutWit.Controller.AI.Vision 1.0.0"));
            Assert.That(root.GetProperty("licenses").GetArrayLength(), Is.EqualTo(1));
            Assert.That(root.GetProperty("images").EnumerateArray().Select(image => image.GetProperty("id").GetInt32()), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(root.GetProperty("images")[0].GetProperty("file_name").GetString(), Is.EqualTo("images/frame_000000001.png"));
            Assert.That(annotations.Count, Is.EqualTo(rows.Sum(row => row.Objects.Count)));
            Assert.That(first.EnumerateObject().Select(member => member.Name),
                Is.EqualTo(new[] { "id", "image_id", "category_id", "segmentation", "area", "bbox", "iscrowd", "pass_index" }));
            Assert.That(first.GetProperty("id").GetInt64(), Is.EqualTo(1 * 65536L + first.GetProperty("pass_index").GetInt32()));
            Assert.That(first.GetProperty("iscrowd").GetInt32(), Is.Zero);
            Assert.That(first.GetProperty("segmentation").GetProperty("size").EnumerateArray().Select(value => value.GetInt32()),
                Is.EqualTo(new[] { VisionGoldenFrames.HEIGHT, VisionGoldenFrames.WIDTH }), "[h, w]");
            Assert.That(first.GetProperty("segmentation").GetProperty("counts").GetString(), Is.EqualTo(rows[0].Objects[0].Rle));
            Assert.That(first.GetProperty("bbox").EnumerateArray().Select(value => value.GetInt32()), Is.EqualTo(rows[0].Objects[0].Box));
            Assert.That(first.GetProperty("area").GetInt64(), Is.EqualTo(rows[0].Objects[0].Pixels));
            Assert.That(root.GetProperty("categories").EnumerateArray().Select(category => category.GetProperty("name").GetString()), Is.EqualTo(new[] { "mug", "bowl" }));
        });
    }

    [Test]
    public void TheRigFrameOfRenderIsWrittenWithItsOwnMasksTest()
    {
        using var golden = JsonDocument.Parse(VisionTestPaths.Read($"{VisionTestPaths.RENDER_FIXTURES}/golden.json"));
        var line = VisionTestRows.LineOfGolden(golden.RootElement.EnumerateArray().First(item => item.GetProperty("file").GetString() == "rig-64-linux.exr").GetProperty("row"));
        var row = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(line)).Row!;
        var manifest = new VisionManifestData
        {
            Name = "rig",
            Categories = [new VisionCategoryData { Id = 1, Name = "part" }],
            Instances = [.. Enumerable.Range(1, 22).Select(value => new VisionInstanceData { PassIndex = value, CategoryId = 1 })]
        };

        var coco = VisionCocoWriter.Write(manifest, [row], "1.0.0", COMPLETED);
        Write("rig-64.json", coco, [row]);

        using var document = JsonDocument.Parse(coco);
        Assert.That(document.RootElement.GetProperty("annotations").GetArrayLength(), Is.EqualTo(19));
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void RowsThatAreNotTheDatasetsAreRefusedTest()
    {
        var manifest = VisionGoldenFrames.Manifest();
        var ok = VisionTestRows.Ok(1, 4, 3, [1, 0, 0, 0, 1, 0, 0, 7, 1, 0, 0, 7]);
        var mapped = VisionTestRows.Ok(2, 4, 3, [1, 0, 0, 0, 1, 0, 0, 2, 1, 0, 0, 2]);
        var failed = VisionTestRows.Failed(3, 4, 3, "index_not_integral");

        Assert.Multiple(() =>
        {
            Assert.Throws<VisionDocumentException>(() => VisionCocoWriter.Write(manifest, [ok], "1.0.0", COMPLETED), "pass_index 7 is not in the manifest");
            Assert.Throws<VisionDocumentException>(() => VisionCocoWriter.Write(manifest, [failed], "1.0.0", COMPLETED));
            Assert.Throws<VisionDocumentException>(() => VisionCocoWriter.Write(manifest, [mapped, mapped], "1.0.0", COMPLETED), "a frame twice");
            Assert.DoesNotThrow(() => VisionCocoWriter.Write(manifest, [mapped], "1.0.0", COMPLETED));
        });
    }

    #endregion

    #region Tools

    /// <summary>
    /// Writes a COCO file for the Python step, with the rows it was written from beside it.
    /// </summary>
    private static void Write(string name, byte[] coco, IEnumerable<VisionAnnotationRow> rows)
    {
        var folder = VisionTestPaths.PythonOut("coco");
        if (folder == null)
            return;

        File.WriteAllBytes(Path.Combine(folder, name), coco);
        File.WriteAllBytes(Path.Combine(folder, Path.ChangeExtension(name, ".rows.jsonl")), VisionTestRows.Blob(rows));
    }

    #endregion
}
