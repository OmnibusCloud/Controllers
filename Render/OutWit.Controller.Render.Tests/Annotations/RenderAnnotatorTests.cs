using System.IO.Compression;
using System.Text;
using System.Text.Json;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// A rendered chunk turned into its two blobs (<see cref="RenderAnnotator.Collect"/>) from files laid out as
/// Blender writes them, in a work folder whose name is a marker: a row a frame in frame order, the filtered
/// PNG of every ok frame in the archive, each EXR deleted once read, the same bytes when it is done again;
/// nothing of the work folder, the machine or its user in the blobs or in what the activity logs; and the
/// faults of a chunk that has no scene or a frame without its files.
/// </summary>
[TestFixture]
public sealed class RenderAnnotatorTests
{
    #region Constants

    private const int SIZE = 64;

    private static readonly (int Frame, string Exr)[] FRAMES =
    [
        (1, "rig-64-linux.exr"),
        (2, "crafted-objects.exr"),
        (3, "crafted-not-integral.exr")
    ];

    #endregion

    #region Fields

    private string m_root = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_root = Path.Combine(Path.GetTempPath(), $"outwit-anonymity-{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_root);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_root))
            Directory.Delete(m_root, recursive: true);
    }

    #endregion

    #region Collect Tests

    [Test]
    public void AChunkBecomesARowAFrameAndAnArchiveOfItsOkImagesTest()
    {
        var (rows, digest, archive, annotations, workDir) = Collect("first");

        var lines = Encoding.UTF8.GetString(annotations).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var statuses = lines.Select(line => JsonDocument.Parse(line).RootElement.GetProperty("status").GetString()).ToList();
        var frames = lines.Select(line => JsonDocument.Parse(line).RootElement.GetProperty("frame").GetInt32()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo(3));
            Assert.That(frames, Is.EqualTo(new[] { 1, 2, 3 }), "frame order");
            Assert.That(statuses, Is.EqualTo(new[] { RenderAnnotationStatus.OK, RenderAnnotationStatus.OK, RenderAnnotationStatus.INDEX_NOT_INTEGRAL }));
            Assert.That(zip.Entries.Select(entry => entry.FullName), Is.EqualTo(new[] { "images/frame_000000001.png", "images/frame_000000002.png" }));
            Assert.That(Directory.GetFiles(workDir, "*.exr"), Is.Empty, "every EXR is deleted once its row is written");
            Assert.That(digest, Has.Length.EqualTo(64));
        });
    }

    [Test]
    public void TheSameChunkGivesTheSameBytesTest()
    {
        var first = Collect("first");
        var second = Collect("second");

        Assert.Multiple(() =>
        {
            Assert.That(second.Archive, Is.EqualTo(first.Archive), "the archive, byte for byte");
            Assert.That(second.Annotations, Is.EqualTo(first.Annotations), "the annotations, byte for byte");
            Assert.That(second.Digest, Is.EqualTo(first.Digest));
        });
    }

    [Test]
    public void AFrameWithoutItsFilesIsBlenderFailedTest()
    {
        var workDir = Prepare("missing");
        File.Delete(Path.Combine(workDir, "png", "png_Image0002.png"));

        var exception = Assert.Throws<RenderAnnotatedFaultException>(() => RenderAnnotator.Collect(
            [1, 2, 3], SIZE, SIZE, frame => BlenderRenderedFiles.Find(Path.Combine(workDir, "f_"), frame, RenderFormat.EXRMultiLayer),
            frame => RenderAnnotator.FindPng(Path.Combine(workDir, "png"), frame),
            Path.Combine(workDir, RenderAnnotator.ARCHIVE_FILE), Path.Combine(workDir, RenderAnnotator.ANNOTATIONS_FILE), CancellationToken.None));

        Assert.That(exception!.Fault, Is.EqualTo(RenderAnnotatedFault.BLENDER_FAILED));
    }

    #endregion

    #region Anonymity Tests

    [Test]
    public void NoBlobCarriesTheWorkFolderTheMachineOrItsUserTest()
    {
        var (_, _, archive, annotations, workDir) = Collect("first");

        Assert.Multiple(() =>
        {
            foreach (var value in Forbidden(workDir))
            {
                Assert.That(Contains(archive, value), Is.False, $"the archive names {value}");
                Assert.That(Contains(annotations, value), Is.False, $"the annotations name {value}");
            }

            using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
            foreach (var entry in zip.Entries)
            {
                using var stream = entry.Open();
                using var png = new MemoryStream();
                stream.CopyTo(png);
                Assert.That(RenderTestPng.ChunkTypes(png.ToArray()).Except(RenderPngFilter.KEPT), Is.Empty, $"{entry.FullName}: only the kept chunks");
            }
        });
    }

    [Test]
    public async Task WhatTheActivityLogsNamesNoPathTest()
    {
        var logger = new RenderCapturingLogger();
        var blobs = new RenderTestBlobService(Path.Combine(m_root, "blobs"));
        var annotator = new RenderAnnotator(blobs, new WitTempStorageDefault(m_root), logger, () => throw new InvalidOperationException("no Blender here"));
        var batch = new RenderTaskBatchData
        {
            SceneBlobId = Guid.NewGuid(),
            Options = new RenderOptionsData { ResolutionX = SIZE, ResolutionY = SIZE },
            Tasks = [new RenderTaskData { Frame = 5, TaskIndex = 4 }, new RenderTaskData { Frame = 6, TaskIndex = 5 }]
        };

        var result = await annotator.AnnotateAsync(batch, Guid.NewGuid(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Fault, Is.EqualTo(RenderAnnotatedFault.DOWNLOAD_FAILED), "the scene blob is not there");
            Assert.That(result.ImagesBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(result.AnnotationsBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(result.Frames, Is.Zero);
            Assert.That(result.FirstFrame, Is.EqualTo(5));
            Assert.That(result.LastFrame, Is.EqualTo(6));
            Assert.That(result.TaskIndex, Is.EqualTo(4));
            Assert.That(result.ReaderVersion, Is.EqualTo("TinyEXR.NET 1.3.0"));
            Assert.That(logger.Lines, Is.Not.Empty);
            Assert.That(logger.Lines, Has.All.StartWith(RenderAnnotator.LOG_PREFIX));
            foreach (var value in Forbidden(m_root))
                Assert.That(logger.Lines, Has.None.Contains(value).IgnoreCase, $"a line names {value}");
            Assert.That(Directory.GetDirectories(m_root, "annotated_*", SearchOption.AllDirectories), Is.Empty, "the chunk's folder is gone");
        });
    }

    [Test]
    public async Task AFileAnotherProcessHoldsIsAFaultTest()
    {
        var logger = new RenderCapturingLogger();
        FileStream? held = null;
        try
        {
            var result = await AnnotateAsync(logger, new RenderTestBlobService(Path.Combine(m_root, "blobs")),
                exrDir => held = new FileStream(Path.Combine(exrDir, "f_0002.exr"), FileMode.Open, FileAccess.ReadWrite, FileShare.None));

            Assert.Multiple(() =>
            {
                Assert.That(result.Fault, Is.EqualTo(RenderAnnotatedFault.BLENDER_FAILED), "an exception would cost the node every chunk of its share");
                Assert.That(result.ImagesBlobId, Is.EqualTo(Guid.Empty));
                Assert.That(result.LabelDigest, Is.Empty);
                Assert.That(logger.Lines, Has.Some.Contains("IOException"), "the node's log says what happened");
                foreach (var value in Forbidden(m_root))
                    Assert.That(logger.Lines, Has.None.Contains(value).IgnoreCase, $"a line names {value}");
            });
        }
        finally
        {
            held?.Dispose();
        }
    }

    [Test]
    public async Task ATransferThatTimesOutIsAFaultAndNoCancelTest()
    {
        var blobs = new TimingOutBlobs(Path.Combine(m_root, "blobs"));

        var result = await AnnotateAsync(new RenderCapturingLogger(), blobs, _ => { });

        Assert.That(result.Fault, Is.EqualTo(RenderAnnotatedFault.UPLOAD_FAILED), "a TaskCanceledException nobody asked for");
    }

    [Test]
    public void ACancelIsACancelTest()
    {
        using var cancel = new CancellationTokenSource();

        Assert.That(async () => await AnnotateAsync(new RenderCapturingLogger(), new RenderTestBlobService(Path.Combine(m_root, "blobs")), _ => cancel.Cancel(), cancel.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void ANodeWithoutBlenderGivesItsShareBackTest()
    {
        var blobs = new RenderTestBlobService(Path.Combine(m_root, "blobs"));
        var annotator = new RenderAnnotator(blobs, new WitTempStorageDefault(m_root), new RenderCapturingLogger(), () => throw new InvalidOperationException("no Blender here"));

        Assert.ThrowsAsync<InvalidOperationException>(() => annotator.AnnotateAsync(Batch(blobs), Guid.NewGuid(), CancellationToken.None),
            "a fault for every chunk would leave them all to the next round");
    }

    [Test]
    public void AChunkWithATileIsRefusedTest()
    {
        var annotator = new RenderAnnotator(new RenderTestBlobService(Path.Combine(m_root, "blobs")), new WitTempStorageDefault(m_root), new RenderCapturingLogger(), () => null!);
        var batch = new RenderTaskBatchData { Tasks = [new RenderTaskData { Frame = 1, TileMaxX = 0.5f }] };

        Assert.ThrowsAsync<InvalidOperationException>(() => annotator.AnnotateAsync(batch, Guid.NewGuid(), CancellationToken.None));
    }

    #endregion

    #region Tools

    /// <summary>
    /// A chunk of three frames on a node whose Blender renders them; <paramref name="rendered"/> is called with the
    /// folder of the EXRs before they are read.
    /// </summary>
    private async Task<RenderAnnotatedBatchData> AnnotateAsync(
        RenderCapturingLogger logger, IWitBlobService blobs, Action<string> rendered, CancellationToken cancellationToken = default)
    {
        BlenderDeviceLadder.ForgetBackends();
        var blender = new RenderTestBlender([]);
        var annotator = new RenderAnnotator(blobs, new WitTempStorageDefault(m_root), logger, () => async (args, token) =>
        {
            var output = await blender.RunAsync(args, token);
            rendered(Path.GetDirectoryName(Directory.GetFiles(m_root, "f_0002.exr", SearchOption.AllDirectories).Single())!);
            return output;
        });
        return await annotator.AnnotateAsync(Batch(blobs), Guid.NewGuid(), cancellationToken);
    }

    private RenderTaskBatchData Batch(IWitBlobService blobs)
    {
        var scene = Path.Combine(m_root, "scene.blend");
        File.WriteAllText(scene, string.Empty);
        return new RenderTaskBatchData
        {
            SceneBlobId = blobs.UploadFileAsync(scene).Result,
            Options = new RenderOptionsData { ResolutionX = SIZE, ResolutionY = SIZE },
            Tasks = [.. Enumerable.Range(1, 3).Select(frame => new RenderTaskData { Frame = frame, TaskIndex = frame - 1 })]
        };
    }

    /// <summary>
    /// A store whose upload of an archive times out, as a transfer does: with the exception of a cancel.
    /// </summary>
    private sealed class TimingOutBlobs(string folder) : IWitBlobService
    {
        private readonly RenderTestBlobService m_blobs = new(folder);

        public Task<string> GetLocalPathAsync(Guid blobId) => m_blobs.GetLocalPathAsync(blobId);

        public Task<Guid> UploadBytesAsync(byte[] data, string fileName) => m_blobs.UploadBytesAsync(data, fileName);

        public Task<Guid> UploadFileAsync(string localFilePath) => localFilePath.EndsWith(RenderAnnotator.ARCHIVE_FILE, StringComparison.Ordinal)
            ? throw new TaskCanceledException("the request timed out")
            : m_blobs.UploadFileAsync(localFilePath);
    }

    private (int Rows, string Digest, byte[] Archive, byte[] Annotations, string WorkDir) Collect(string name)
    {
        var workDir = Prepare(name);
        var archivePath = Path.Combine(workDir, RenderAnnotator.ARCHIVE_FILE);
        var annotationsPath = Path.Combine(workDir, RenderAnnotator.ANNOTATIONS_FILE);
        var (rows, digest) = RenderAnnotator.Collect(
            FRAMES.Select(item => item.Frame).ToList(), SIZE, SIZE,
            frame => BlenderRenderedFiles.Find(Path.Combine(workDir, "f_"), frame, RenderFormat.EXRMultiLayer),
            frame => RenderAnnotator.FindPng(Path.Combine(workDir, "png"), frame),
            archivePath, annotationsPath, CancellationToken.None);

        return (rows, digest, File.ReadAllBytes(archivePath), File.ReadAllBytes(annotationsPath), workDir);
    }

    /// <summary>
    /// A chunk's files as Blender writes them: f_0001.exr beside the folder png/ of png_Image0001.png, each PNG
    /// with the chunks of Blender's File Output node and a text chunk naming the work folder.
    /// </summary>
    private string Prepare(string name)
    {
        var workDir = Path.Combine(m_root, name, "work");
        Directory.CreateDirectory(Path.Combine(workDir, "png"));
        var pathText = RenderTestPng.Chunk("tEXt", Encoding.Latin1.GetBytes("File\0" + workDir));
        foreach (var (frame, exr) in FRAMES)
        {
            File.WriteAllBytes(Path.Combine(workDir, $"f_{frame:D4}.exr"), RenderAnnotationFixtures.Read(exr));
            var png = RenderTestPng.Build(SIZE, SIZE, before: RenderTestPng.BLENDER_CHUNKS, salt: frame);
            var withPath = png[..^12].Concat(pathText).Concat(png[^12..]).ToArray();
            File.WriteAllBytes(Path.Combine(workDir, "png", $"png_Image{frame:D4}.png"), withPath);
        }

        return workDir;
    }

    /// <summary>
    /// What no blob and no log line may hold: the work folder (both separators), the marker folder's name, the
    /// temp folder, the machine's name and its user's name.
    /// </summary>
    private static List<string> Forbidden(string folder)
    {
        var marker = folder.Split('\\', '/').FirstOrDefault(part => part.StartsWith("outwit-anonymity-", StringComparison.Ordinal));
        var values = new List<string?>
        {
            folder, folder.Replace('\\', '/'), marker, Path.GetTempPath().TrimEnd('\\', '/'), Environment.MachineName, Environment.UserName
        };
        return values.OfType<string>().Where(value => value.Length >= 3).Distinct().ToList();
    }

    /// <summary>
    /// Whether bytes hold a value, in any case, as UTF-8 or UTF-16.
    /// </summary>
    private static bool Contains(byte[] data, string value)
    {
        var lower = data.Select(item => item is >= (byte)'A' and <= (byte)'Z' ? (byte)(item + 32) : item).ToArray();
        var wanted = value.ToLowerInvariant();
        return lower.AsSpan().IndexOf(Encoding.UTF8.GetBytes(wanted)) >= 0
               || lower.AsSpan().IndexOf(Encoding.Unicode.GetBytes(wanted)) >= 0;
    }

    #endregion
}
