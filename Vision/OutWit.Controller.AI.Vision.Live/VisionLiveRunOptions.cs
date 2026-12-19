using System.Globalization;
using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live;

/// <summary>
/// The options of a run on the command line, by the names of the options document (<c>vision.options@1</c>): what is
/// not given is the controller's default (a number left at 0, the default sampling rate of a new instance). A preview
/// takes the frames, the resolution, the samples and the denoiser: the controller makes the rest of its options
/// (<see cref="VisionOptionsRules.Preview"/>).
/// </summary>
internal static class VisionLiveRunOptions
{
    #region Constants

    /// <summary><c>firstFrame</c>.</summary>
    public const string FIRST = "--first";

    /// <summary><c>lastFrame</c>.</summary>
    public const string LAST = "--last";

    /// <summary><c>resolutionX</c> and <c>resolutionY</c>, as <c>WxH</c>.</summary>
    public const string RESOLUTION = "--resolution";

    /// <summary><c>samples</c>.</summary>
    public const string SAMPLES = "--samples";

    /// <summary><c>denoise</c>: a flag.</summary>
    public const string DENOISE = "--denoise";

    /// <summary><c>samplingRate</c>.</summary>
    public const string RATE = "--rate";

    /// <summary><c>batchSize</c>.</summary>
    public const string BATCH = "--batch";

    #endregion

    #region Functions

    /// <summary>
    /// Reads the options of a run.
    /// </summary>
    /// <param name="values">The options given, by name.</param>
    /// <param name="preview">Whether the run is a preview: the first frame defaults to 1 and the last to the 32nd.</param>
    /// <param name="error">What is wrong with a value; null when every value is read.</param>
    /// <returns>The options; null when a value is refused.</returns>
    public static VisionOptionsData? Read(IReadOnlyDictionary<string, string> values, bool preview, out string? error)
    {
        var options = new VisionOptionsData();
        error = null;
        if (!Whole(values, FIRST, out var first, ref error) || !Whole(values, LAST, out var last, ref error)
            || !Whole(values, SAMPLES, out var samples, ref error) || !Whole(values, BATCH, out var batch, ref error))
            return null;

        if (!preview && (first == null || last == null))
        {
            error = $"a run needs {FIRST} and {LAST}: the frames it renders";
            return null;
        }

        options.FirstFrame = first ?? 1;
        options.LastFrame = last ?? options.FirstFrame + VisionOptionsRules.PREVIEW_FRAMES - 1;
        options.Samples = samples ?? 0;
        options.BatchSize = batch ?? 0;
        options.Denoise = values.ContainsKey(DENOISE);

        if (values.TryGetValue(RESOLUTION, out var resolution))
        {
            var parts = resolution.Split('x');
            if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var height))
            {
                error = $"{RESOLUTION} takes WxH in whole pixels (320x240), not '{Shown(resolution)}'";
                return null;
            }

            options.ResolutionX = width;
            options.ResolutionY = height;
        }

        if (values.TryGetValue(RATE, out var rate))
        {
            if (!double.TryParse(rate, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var share))
            {
                error = $"{RATE} takes a share of the chunks (0.05), not '{Shown(rate)}'";
                return null;
            }

            options.SamplingRate = share;
        }

        return options;
    }

    /// <summary>
    /// The options as the command line names them, in one line.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The line.</returns>
    public static string Describe(VisionOptionsData options)
    {
        string Or(int value, string otherwise) => value > 0 ? value.ToString(CultureInfo.InvariantCulture) : otherwise;
        var resolution = options.ResolutionX > 0 ? $"{options.ResolutionX}x{options.ResolutionY}" : "the scene's";
        return $"frames {options.FirstFrame}..{options.LastFrame}, resolution {resolution}, samples {Or(options.Samples, "the scene's")}, "
               + $"denoise {(options.Denoise ? "on" : "off")}, sampling rate {options.SamplingRate.ToString(CultureInfo.InvariantCulture)}, "
               + $"batch {Or(options.BatchSize, "the default")}{(options.Preview ? ", a preview" : "")}";
    }

    #endregion

    #region Tools

    private static bool Whole(IReadOnlyDictionary<string, string> values, string name, out int? value, ref string? error)
    {
        value = null;
        if (!values.TryGetValue(name, out var text))
            return true;

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            error = $"{name} takes a whole number, not '{Shown(text)}'";
            return false;
        }

        value = number;
        return true;
    }

    private static string Shown(string argument)
    {
        return argument.Length <= 64 ? argument : argument[..64];
    }

    #endregion
}
