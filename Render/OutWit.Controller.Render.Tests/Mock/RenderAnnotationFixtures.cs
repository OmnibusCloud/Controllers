using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using OutWit.Controller.Render.Tests.Utils;

namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// The fixtures of the annotated batch's tests, under <c>Annotations/Fixtures/</c> of this project:
/// <list type="bullet">
/// <item>64x64 multipart EXRs as the pinned Blender writes them for <c>Render.FrameBatch.Annotated</c> (half,
/// ZIP, the object index on, every stamp off): frame 1 of a rig of 22 labelled objects rendered on Linux,
/// Windows and macOS, and a frame of a two-object scene;</item>
/// <item>crafted EXRs laid out as Blender lays them out, each with one thing wrong or one thing to show
/// (a value that is not an integer, out of range, more than 4,096 objects, two index channels, ...);</item>
/// <item><c>golden.json</c>: what each EXR's row must be, computed from the file by OpenEXR, numpy and
/// pycocotools 2.0.11, with its label digest;</item>
/// <item><c>rle-pycocotools.zip</c>: binary masks and index images with pycocotools' compressed RLE, area and
/// box for each object;</item>
/// <item><c>hostile-exr.tar.gz</c>: 153 EXR files cut, fuzzed or written to lie, each with the task size it
/// is read for and what a correct reader does with it;</item>
/// <item><c>cross-platform-rows.jsonl</c>: real rows of <c>Render.FrameBatch.Annotated</c>, frames 5 and 33 of the
/// Blender workflow's 22-object rig at 256x256 as Linux, Windows and macOS wrote them, each line the frame, the
/// platform and the row's line byte for byte: the frames whose labels macOS rendered one pixel apart.</item>
/// </list>
/// </summary>
internal static class RenderAnnotationFixtures
{
    #region Constants

    private const string FIXTURES_SUBPATH = "Render/OutWit.Controller.Render.Tests/Annotations/Fixtures";

    #endregion

    #region Functions

    /// <summary>The fixtures folder.</summary>
    /// <returns>Its path.</returns>
    public static string Folder()
    {
        var root = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(root, Is.Not.Null, "The solution root was not found.");
        return Path.Combine(root!, FIXTURES_SUBPATH.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>A fixture's bytes.</summary>
    /// <param name="name">Its file name.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Read(string name)
    {
        return File.ReadAllBytes(Path.Combine(Folder(), name));
    }

    /// <summary>The golden cases: each EXR fixture with what its row must be.</summary>
    /// <returns>The cases, parsed.</returns>
    public static JsonElement[] Golden()
    {
        using var document = JsonDocument.Parse(Read("golden.json"));
        return document.RootElement.EnumerateArray().Select(item => item.Clone()).ToArray();
    }

    /// <summary>The golden case of one EXR fixture.</summary>
    /// <param name="file">The fixture's file name.</param>
    /// <returns>The case.</returns>
    public static JsonElement Golden(string file)
    {
        return Golden().Single(item => item.GetProperty("file").GetString() == file);
    }

    /// <summary>The RLE cases: every mask or index image and pycocotools' objects for it.</summary>
    /// <returns>(source, kind, width, height, pixels, expected objects) for each.</returns>
    public static List<(string Source, string Kind, int Width, int Height, byte[] Data, JsonElement Objects)> RleCases()
    {
        var cases = new List<(string, string, int, int, byte[], JsonElement)>();
        using var archive = new ZipArchive(new MemoryStream(Read("rle-pycocotools.zip")), ZipArchiveMode.Read);
        using var reader = new StreamReader(archive.GetEntry("expected.jsonl")!.Open());
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
                continue;

            using var row = JsonDocument.Parse(line);
            var root = row.RootElement;
            var source = root.GetProperty("source").GetString()!;
            using var data = new MemoryStream();
            using (var stream = archive.GetEntry("masks/" + source)!.Open())
                stream.CopyTo(data);

            cases.Add((source, root.GetProperty("kind").GetString()!, root.GetProperty("width").GetInt32(),
                root.GetProperty("height").GetInt32(), data.ToArray(), root.GetProperty("objects").Clone()));
        }

        return cases;
    }

    /// <summary>The hostile EXR cases.</summary>
    /// <returns>(file, group, expect, task width, task height, bytes) for each.</returns>
    public static List<(string File, string Group, string Expect, int Width, int Height, byte[] Data)> HostileCases()
    {
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using (var gzip = new GZipStream(new MemoryStream(Read("hostile-exr.tar.gz")), CompressionMode.Decompress))
        using (var tar = new TarReader(gzip))
        {
            while (tar.GetNextEntry() is { } entry)
            {
                if (entry.EntryType == TarEntryType.Directory)
                    continue;

                // An empty file (a hostile case of zero bytes) has no data stream.
                using var data = new MemoryStream();
                entry.DataStream?.CopyTo(data);
                files[entry.Name] = data.ToArray();
            }
        }

        using var cases = JsonDocument.Parse(files["cases.json"]);
        return cases.RootElement.EnumerateArray()
            .Select(item =>
            {
                var file = item.GetProperty("file").GetString()!;
                var task = item.GetProperty("task");
                return (file, item.GetProperty("group").GetString()!, item.GetProperty("expect").GetString()!,
                    task[0].GetInt32(), task[1].GetInt32(), files["files/" + file]);
            })
            .ToList();
    }

    #endregion
}
