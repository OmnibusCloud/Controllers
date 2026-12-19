using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// What the rig's nodes render, from fixtures and without Blender: the label image of every frame on every platform,
/// row-major (<c>labels[y * SIDE + x]</c>), 64 by 64. Most frames are made of a few rectangles that move with the
/// frame number; every frame whose number is 5 modulo 8 is the frame Render's fixtures hold as rendered on Linux,
/// Windows and macOS (<c>rig-64-*.exr</c>), with 22 objects. Those three renders are the same bits; here the platforms
/// differ as the platforms' Blender builds were measured to differ: Windows and macOS each move one pixel on an object
/// boundary, each another one, so that the three copies of such a frame have three label digests and every two of them
/// agree within the tolerance. The PNG of a frame differs by platform too, as it does.
/// </summary>
internal static class VisionRigFrames
{
    #region Constants

    /// <summary>The frames' width and height.</summary>
    public const int SIDE = 64;

    /// <summary>The platforms a node can render as: 0 Linux, 1 Windows, 2 macOS.</summary>
    public const int PLATFORMS = 3;

    /// <summary>The Blender version the rig's answers name.</summary>
    public const string BLENDER = "Blender 5.1.0";

    /// <summary>The EXR reader the rig's answers name.</summary>
    public const string READER = "TinyEXR.NET 1.3.0";

    /// <summary>The pass index no instance of the manifest maps.</summary>
    public const int UNMAPPED = 99;

    /// <summary>The fixture of the frame rendered on three platforms.</summary>
    private const string PLATFORM_FIXTURE = "rig-64-linux.exr";

    /// <summary>The objects of the platform frame: pass indices 1 to 22.</summary>
    private const int PASSES = 22;

    private static readonly Lazy<int[]> PLATFORM_FRAME = new(ReadPlatformFrame);

    private static readonly Lazy<(int Pixel, int Label)[]> FLIPS = new(() => Flips(PLATFORM_FRAME.Value));

    #endregion

    #region Functions

    /// <summary>The rig's manifest: three classes, every pass index of the platform frame an instance.</summary>
    /// <returns>The manifest.</returns>
    public static VisionManifestData Manifest()
    {
        return new VisionManifestData
        {
            Name = "rig-on-three-platforms",
            Categories =
            [
                new VisionCategoryData { Id = 1, Name = "cube", Supercategory = "shape" },
                new VisionCategoryData { Id = 2, Name = "sphere", Supercategory = "shape" },
                new VisionCategoryData { Id = 3, Name = "cone", Supercategory = "shape" }
            ],
            Instances = [.. Enumerable.Range(1, PASSES).Select(pass => new VisionInstanceData { PassIndex = pass, CategoryId = (pass - 1) % 3 + 1 })],
            Licence = "CC0-1.0",
            Description = "Shapes on a plane, the engine rig of the Vision controller."
        };
    }

    /// <summary>The Cycles samples the rig's scene sets: what its inventory says.</summary>
    public const int SCENE_SAMPLES = 32;

    /// <summary>
    /// The rig's template inventory as <c>Render.ValidateBlend</c> writes it (its data as JSON, System.Text.Json's
    /// defaults): Cycles, one view layer, an object for every pass index of the manifest, and the scene's settings as
    /// Render writes them from 1.24.0 on (frames 1 to 100,000, the rig's resolution at 100 %, <see cref="SCENE_SAMPLES"/>).
    /// </summary>
    /// <returns>The inventory's text.</returns>
    public static string Inventory()
    {
        return JsonSerializer.Serialize(new RenderValidateBlendData
        {
            IsValid = true,
            SceneEngine = "CYCLES",
            RenderedViewLayers = ["ViewLayer"],
            Objects = [.. Enumerable.Range(1, PASSES).Select(pass => new RenderObjectPassIndexData { Name = $"Object.{pass:D3}", Type = "MESH", PassIndex = pass })],
            FrameStart = 1,
            FrameEnd = 100_000,
            FrameStep = 1,
            ResolutionX = SIDE,
            ResolutionY = SIDE,
            ResolutionPercentage = 100,
            CyclesSamples = SCENE_SAMPLES
        });
    }

    /// <summary>Whether a frame is the one rendered on three platforms.</summary>
    /// <param name="frame">The frame.</param>
    /// <returns>True for every frame whose number is 5 modulo 8.</returns>
    public static bool IsPlatformFrame(int frame)
    {
        return frame % 8 == 5;
    }

    /// <summary>The labels of a frame as a node of a platform renders it.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="platform">The platform: 0, 1 or 2.</param>
    /// <returns>The label image, row-major.</returns>
    public static int[] Labels(int frame, int platform)
    {
        if (!IsPlatformFrame(frame))
            return Synthetic(frame);

        var labels = (int[])PLATFORM_FRAME.Value.Clone();
        if (platform > 0)
        {
            var (pixel, label) = FLIPS.Value[platform - 1];
            labels[pixel] = label;
        }

        return labels;
    }

    /// <summary>What a liar makes of a frame: on every fourth frame (1 modulo 4) the object of pass index 1 moves one pixel right.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="labels">Its honest labels.</param>
    /// <returns>The labels it returns.</returns>
    public static int[] Shifted(int frame, int[] labels)
    {
        if (frame % 4 != 1)
            return labels;

        var shifted = (int[])labels.Clone();
        for (var i = 0; i < labels.Length; i++)
        {
            if (labels[i] == 1)
                shifted[i] = 0;
        }

        for (var i = 0; i < labels.Length; i++)
        {
            if (labels[i] == 1 && i % SIDE < SIDE - 1)
                shifted[i + 1] = 1;
        }

        return shifted;
    }

    /// <summary>A frame with an object whose pass index the manifest does not map: a block of <see cref="UNMAPPED"/> on the background.</summary>
    /// <param name="labels">The frame's labels.</param>
    /// <returns>The labels with the block.</returns>
    public static int[] WithUnmapped(int[] labels)
    {
        var marked = (int[])labels.Clone();
        for (var y = 28; y < 31; y++)
        {
            for (var x = 28; x < 31; x++)
                marked[y * SIDE + x] = UNMAPPED;
        }

        return marked;
    }

    /// <summary>The PNG a node of a platform writes for a frame: an 8-bit RGB image of the frame's size, other bytes on every platform.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="platform">The platform.</param>
    /// <returns>The PNG's bytes.</returns>
    public static byte[] Png(int frame, int platform)
    {
        return VisionTestArchive.Png(SIDE, SIDE, salt: frame * PLATFORMS + platform);
    }

    /// <summary>The row of a frame, its image the PNG of its platform.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="labels">Its labels, row-major.</param>
    /// <param name="png">Its PNG.</param>
    /// <returns>The row.</returns>
    public static VisionAnnotationRow Row(int frame, int[] labels, byte[] png)
    {
        return VisionTestRows.Ok(frame, SIDE, SIDE, labels, Convert.ToHexStringLower(SHA256.HashData(png)));
    }

    /// <summary>The honest rows of frames on a platform.</summary>
    /// <param name="frames">The frames.</param>
    /// <param name="platform">The platform.</param>
    /// <returns>The rows.</returns>
    public static List<VisionAnnotationRow> Rows(IEnumerable<int> frames, int platform)
    {
        return [.. frames.Select(frame => Row(frame, Labels(frame, platform), Png(frame, platform)))];
    }

    /// <summary>The package digest of the honest rows of frames on a platform.</summary>
    /// <param name="frames">The frames.</param>
    /// <param name="platform">The platform.</param>
    /// <returns>The digest.</returns>
    public static string Digest(IEnumerable<int> frames, int platform)
    {
        return VisionLabelDigest.OfPackage(Rows(frames, platform).Select(row => row.LabelDigest));
    }

    #endregion

    #region Tools

    /// <summary>A frame of rectangles that move with its number; every 32nd frame is empty.</summary>
    private static int[] Synthetic(int frame)
    {
        var labels = new int[SIDE * SIDE];
        if (frame % 32 == 0)
            return labels;

        Fill(labels, 1, 4 + frame % 16, 4, 8, 6);
        Fill(labels, 2, 40, 8 + frame % 10, 6, 10);
        if (frame % 5 != 0)
            Fill(labels, 3, 10 + frame % 7, 40, 12, 8);
        if (frame % 3 == 0)
            Fill(labels, 4, 50, 50, 5, 5);

        return labels;
    }

    private static void Fill(int[] labels, int value, int x, int y, int width, int height)
    {
        for (var row = y; row < Math.Min(y + height, SIDE); row++)
        {
            for (var column = x; column < Math.Min(x + width, SIDE); column++)
                labels[row * SIDE + column] = value;
        }
    }

    /// <summary>The platform frame's labels, row-major, decoded from its golden row.</summary>
    private static int[] ReadPlatformFrame()
    {
        using var golden = JsonDocument.Parse(VisionTestPaths.Read($"{VisionTestPaths.RENDER_FIXTURES}/golden.json"));
        var entry = golden.RootElement.EnumerateArray().First(item => item.GetProperty("file").GetString() == PLATFORM_FIXTURE);
        var reading = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(VisionTestRows.LineOfGolden(entry.GetProperty("row"))));
        var row = reading.Row ?? throw new InvalidOperationException($"the golden row of {PLATFORM_FIXTURE} is refused: {reading.Word}");

        // The comparison's labels are column-major: index x * height + y.
        var columns = VisionRowComparison.Labels(row);
        var labels = new int[SIDE * SIDE];
        for (var x = 0; x < SIDE; x++)
        {
            for (var y = 0; y < SIDE; y++)
                labels[y * SIDE + x] = columns[x * SIDE + y];
        }

        return labels;
    }

    /// <summary>
    /// The pixels the second and the third platform move, and the label each takes: pixels of an object of more than
    /// ten pixels with a neighbour of its own label and a neighbour of another one, the second far from the first and
    /// of another object. Each takes its other neighbour's label, so it stays on a boundary in every copy.
    /// </summary>
    private static (int Pixel, int Label)[] Flips(int[] labels)
    {
        var sizes = labels.GroupBy(label => label).ToDictionary(group => group.Key, group => group.Count());
        var candidates = new List<(int Pixel, int Label)>();
        for (var y = 1; y < SIDE - 1; y++)
        {
            for (var x = 1; x < SIDE - 1; x++)
            {
                var pixel = y * SIDE + x;
                var label = labels[pixel];
                if (label == 0 || sizes[label] <= 10)
                    continue;

                int[] neighbours = [labels[pixel - SIDE], labels[pixel + SIDE], labels[pixel - 1], labels[pixel + 1]];
                var other = neighbours.FirstOrDefault(value => value != label, -1);
                if (neighbours.Contains(label) && other >= 0)
                    candidates.Add((pixel, other));
            }
        }

        var first = candidates[0];
        var second = candidates.First(candidate => labels[candidate.Pixel] != labels[first.Pixel]
                                                   && Math.Abs(candidate.Pixel % SIDE - first.Pixel % SIDE) + Math.Abs(candidate.Pixel / SIDE - first.Pixel / SIDE) > 6);
        return [first, second];
    }

    #endregion
}
