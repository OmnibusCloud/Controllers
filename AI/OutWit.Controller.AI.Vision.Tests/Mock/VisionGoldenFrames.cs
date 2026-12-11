using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The frames of the golden runs: a 16x12 rig of three objects whose places are functions of the frame
/// (sample = frame), drawn in a fixed order so that later objects hide earlier ones, a frame in sixteen
/// empty; and the rows Render writes for them, honest or from a node that lies (an object shifted on
/// some frames, or one dropped on others). The manifest maps two objects to <c>mug</c> and one to
/// <c>bowl</c>; the structural run's adds <c>plate</c>, which no frame shows.
/// </summary>
internal static class VisionGoldenFrames
{
    #region Constants

    /// <summary>The frames' width.</summary>
    public const int WIDTH = 16;

    /// <summary>The frames' height.</summary>
    public const int HEIGHT = 12;

    /// <summary>The rows an honest node writes.</summary>
    public const string HONEST = "honest";

    /// <summary>A node that shifts object 1 one pixel right on every frame f with f % 4 == 1.</summary>
    public const string SHIFTED = "shifted";

    /// <summary>A node that drops object 3 on every frame f with f % 3 == 0.</summary>
    public const string DROPPED = "dropped";

    #endregion

    #region Functions

    /// <summary>The golden runs' manifest.</summary>
    /// <param name="plate">Whether it lists a third class no frame shows.</param>
    /// <returns>The manifest.</returns>
    public static VisionManifestData Manifest(bool plate = false)
    {
        var manifest = new VisionManifestData
        {
            Name = "objects-on-plane",
            Categories =
            [
                new VisionCategoryData { Id = 1, Name = "mug", Supercategory = "kitchen" },
                new VisionCategoryData { Id = 2, Name = "bowl", Supercategory = "kitchen" }
            ],
            Instances =
            [
                new VisionInstanceData { PassIndex = 1, CategoryId = 1 },
                new VisionInstanceData { PassIndex = 2, CategoryId = 1 },
                new VisionInstanceData { PassIndex = 3, CategoryId = 2 }
            ],
            Parameters = [new VisionParameterData { Name = "camera_jitter", Range = "±0.2 m" }],
            Licence = "CC0-1.0",
            Description = "Mugs and bowls on a plane, a test rig of the Vision controller."
        };

        if (plate)
        {
            manifest.Categories.Add(new VisionCategoryData { Id = 3, Name = "plate", Supercategory = "kitchen" });
            manifest.Instances.Add(new VisionInstanceData { PassIndex = 4, CategoryId = 3 });
        }

        return manifest;
    }

    /// <summary>
    /// A frame's object index, row-major from the top.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="variant">Whose rows: <see cref="HONEST"/>, <see cref="SHIFTED"/> or <see cref="DROPPED"/>.</param>
    /// <returns>The index.</returns>
    public static int[] Labels(int frame, string variant = HONEST)
    {
        var labels = new int[WIDTH * HEIGHT];
        if (frame % 16 == 0)
            return labels;

        var shift = variant == SHIFTED && frame % 4 == 1 ? 1 : 0;
        Fill(labels, 1, frame % 8 + shift, 1, 4, 3);
        if (frame % 5 != 0)
            Fill(labels, 2, 11, frame % 6, 3, 4);
        if (frame % 7 != 0 && !(variant == DROPPED && frame % 3 == 0))
            Fill(labels, 3, 2 + frame % 3, 7, 6, 4);

        return labels;
    }

    /// <summary>
    /// The rows of a range of frames, all <c>ok</c>.
    /// </summary>
    /// <param name="first">The first frame.</param>
    /// <param name="last">The last frame.</param>
    /// <param name="variant">Whose rows.</param>
    /// <returns>The rows, in frame order.</returns>
    public static List<VisionAnnotationRow> Rows(int first, int last, string variant = HONEST)
    {
        return [.. Enumerable.Range(first, last - first + 1).Select(frame => VisionTestRows.Ok(frame, WIDTH, HEIGHT, Labels(frame, variant)))];
    }

    #endregion

    #region Tools

    private static void Fill(int[] labels, int value, int x, int y, int width, int height)
    {
        for (var row = y; row < Math.Min(y + height, HEIGHT); row++)
        {
            for (var column = x; column < Math.Min(x + width, WIDTH); column++)
                labels[row * WIDTH + column] = value;
        }
    }

    #endregion
}
