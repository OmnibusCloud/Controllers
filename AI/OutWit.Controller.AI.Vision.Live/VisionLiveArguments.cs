using System.Globalization;
using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live;

/// <summary>
/// The command line of the tool, read strictly: a verb, its positional arguments, options of the form
/// <c>--name value</c>, and the one flag <c>--denoise</c>. An option the verb does not take, an option given twice, an
/// option without a value and a value of the wrong shape are refused with a sentence, before anything is read or sent.
/// The options of a run are named as the run's options document names them (<c>--first</c> is <c>firstFrame</c>,
/// <c>--rate</c> is <c>samplingRate</c>, ...); whether a number is in its range is the controller's rule
/// (<see cref="VisionOptionsRules"/>), held by the command before anything is sent.
/// </summary>
internal sealed class VisionLiveArguments
{
    #region Constants

    /// <summary>The folder a run's products go to, or a preflight is saved in.</summary>
    public const string OUT = "--out";

    /// <summary>The file of the names no line, document or archive may hold: machines, users, node ids, one a line.</summary>
    public const string NAMES = "--names";

    /// <summary>Which archives a run downloads: <c>all</c>, <c>sample</c> or <c>none</c>.</summary>
    public const string IMAGES = "--images";

    /// <summary>How many shards' images are checked whole (the rest by their headers).</summary>
    public const string SAMPLE = "--sample";

    /// <summary>A kit's <c>EXPECTED.json</c>.</summary>
    public const string EXPECTED = "--expected";

    /// <summary>The run of the kit's expectations the folder is held to.</summary>
    public const string RUN = "--run";

    /// <summary>The manifest the run was given: its SHA-256 and its classes are held to the documents.</summary>
    public const string MANIFEST = "--manifest";

    /// <summary>The template the run was given: its SHA-256 is held to the provenance.</summary>
    public const string TEMPLATE = "--template";

    /// <summary>A Python with pycocotools: the COCO files are loaded in it.</summary>
    public const string PYTHON = "--python";

    /// <summary>The default number of shards whose images are checked whole.</summary>
    public const int DEFAULT_SAMPLE = 16;

    private const string OPTION_PREFIX = "--";

    private static readonly string[] HELP = ["-h", "--help"];

    private static readonly string[] RUN_OPTIONS = [VisionLiveRunOptions.FIRST, VisionLiveRunOptions.LAST, VisionLiveRunOptions.RESOLUTION, VisionLiveRunOptions.SAMPLES, VisionLiveRunOptions.DENOISE];

    private static readonly IReadOnlyDictionary<string, (VisionLiveVerb Verb, int Inputs, string[] Options)> VERBS =
        new Dictionary<string, (VisionLiveVerb Verb, int Inputs, string[] Options)>(StringComparer.Ordinal)
        {
            ["preflight"] = (VisionLiveVerb.Preflight, 2, [.. RUN_OPTIONS, VisionLiveRunOptions.RATE, VisionLiveRunOptions.BATCH, OUT, NAMES]),
            ["preview"] = (VisionLiveVerb.Preview, 2, [.. RUN_OPTIONS, OUT, NAMES, IMAGES, SAMPLE, PYTHON]),
            ["dataset"] = (VisionLiveVerb.Dataset, 2, [.. RUN_OPTIONS, VisionLiveRunOptions.RATE, VisionLiveRunOptions.BATCH, OUT, NAMES, IMAGES, SAMPLE, PYTHON]),
            ["fetch"] = (VisionLiveVerb.Fetch, 1, [OUT, NAMES, IMAGES, SAMPLE, PYTHON]),
            ["check"] = (VisionLiveVerb.Check, 1, [EXPECTED, RUN, MANIFEST, TEMPLATE, PYTHON, NAMES, SAMPLE]),
            ["leaks"] = (VisionLiveVerb.Leaks, 1, [NAMES])
        };

    #endregion

    #region Constructors

    private VisionLiveArguments(VisionLiveVerb verb, string word, IReadOnlyList<string> inputs, IReadOnlyDictionary<string, string> values)
    {
        Verb = verb;
        Word = word;
        Inputs = inputs;
        Output = values.GetValueOrDefault(OUT);
        NamesFile = values.GetValueOrDefault(NAMES);
        Expected = values.GetValueOrDefault(EXPECTED);
        Run = values.GetValueOrDefault(RUN);
        Manifest = values.GetValueOrDefault(MANIFEST);
        Template = values.GetValueOrDefault(TEMPLATE);
        Python = values.GetValueOrDefault(PYTHON);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a command line.
    /// </summary>
    /// <param name="args">The arguments after the program's name.</param>
    /// <param name="error">Why the command line was refused; null when it was read, or when help was asked for.</param>
    /// <returns>The command; null when it was refused or when help was asked for (then <paramref name="error"/> is null).</returns>
    public static VisionLiveArguments? Parse(IReadOnlyList<string> args, out string? error)
    {
        error = null;
        if (args.Count == 0)
        {
            error = "no verb was given";
            return null;
        }

        if (HELP.Contains(args[0]) || args[0] == "help")
            return null;

        if (!VERBS.TryGetValue(args[0], out var verb))
        {
            error = $"'{Shown(args[0])}' is not a verb of the tool";
            return null;
        }

        var inputs = new List<string>();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 1; index < args.Count; index++)
        {
            var argument = args[index];
            if (HELP.Contains(argument))
                return null;

            if (!argument.StartsWith(OPTION_PREFIX, StringComparison.Ordinal))
            {
                inputs.Add(argument);
                continue;
            }

            if (!verb.Options.Contains(argument))
            {
                error = $"'{Shown(argument)}' is not an option of {args[0]}";
                return null;
            }

            if (values.ContainsKey(argument))
            {
                error = $"{argument} is given twice";
                return null;
            }

            if (argument == VisionLiveRunOptions.DENOISE)
            {
                values[argument] = "true";
                continue;
            }

            if (index + 1 >= args.Count || args[index + 1].StartsWith(OPTION_PREFIX, StringComparison.Ordinal))
            {
                error = $"{argument} needs a value";
                return null;
            }

            values[argument] = args[++index];
        }

        if (inputs.Count != verb.Inputs)
        {
            error = $"{args[0]} takes {verb.Inputs} argument(s) besides its options, not {inputs.Count}";
            return null;
        }

        var arguments = new VisionLiveArguments(verb.Verb, args[0], inputs, values);
        return arguments.Read(values, out error) ? arguments : null;
    }

    #endregion

    #region Tools

    /// <summary>Reads what the verb's arguments and options are made of: the job's id, the options of a run, the images, the sample.</summary>
    private bool Read(IReadOnlyDictionary<string, string> values, out string? error)
    {
        error = null;
        if (Verb == VisionLiveVerb.Fetch)
        {
            if (!Guid.TryParse(Inputs[0], out var id))
            {
                error = $"'{Shown(Inputs[0])}' is not a job id (preview and dataset print it: \"VisionDataset submitted: job <id>\")";
                return false;
            }

            Job = id;
        }

        if (Verb is VisionLiveVerb.Preflight or VisionLiveVerb.Preview or VisionLiveVerb.Dataset)
        {
            var options = VisionLiveRunOptions.Read(values, preview: Verb == VisionLiveVerb.Preview, out error);
            if (options == null)
                return false;

            Options = options;
        }

        if (values.TryGetValue(IMAGES, out var images))
        {
            if (!TryWord(images, out var parsed))
            {
                error = $"{IMAGES} takes all, sample or none, not '{Shown(images)}'";
                return false;
            }

            Images = parsed;
        }

        if (values.TryGetValue(SAMPLE, out var sample))
        {
            if (!int.TryParse(sample, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 1)
            {
                error = $"{SAMPLE} takes a whole number of shards, 1 or more, not '{Shown(sample)}'";
                return false;
            }

            Sample = count;
        }

        if ((Expected == null) != (Run == null))
        {
            error = $"{EXPECTED} and {RUN} go together: the kit's expectations and the run of them the folder is held to";
            return false;
        }

        if (Verb == VisionLiveVerb.Leaks && NamesFile == null)
        {
            error = $"leaks needs {NAMES} <file>: the machines, users and node ids to look for, one a line";
            return false;
        }

        return true;
    }

    private static bool TryWord(string text, out VisionLiveImages images)
    {
        images = text switch
        {
            "all" => VisionLiveImages.All,
            "sample" => VisionLiveImages.Sample,
            "none" => VisionLiveImages.None,
            _ => (VisionLiveImages)(-1)
        };
        return Enum.IsDefined(images);
    }

    /// <summary>What of an argument a refusal repeats: at most 64 characters.</summary>
    private static string Shown(string argument)
    {
        return argument.Length <= 64 ? argument : argument[..64];
    }

    #endregion

    #region Properties

    /// <summary>What the tool is asked to do.</summary>
    public VisionLiveVerb Verb { get; }

    /// <summary>The verb as it was written.</summary>
    public string Word { get; }

    /// <summary>The positional arguments: the template and the manifest; the job's id; the folder.</summary>
    public IReadOnlyList<string> Inputs { get; }

    /// <summary>The value of <c>--out</c>; null when it was not given.</summary>
    public string? Output { get; }

    /// <summary>The file of names (<c>--names</c>); null when it was not given.</summary>
    public string? NamesFile { get; }

    /// <summary>The kit's expectations (<c>--expected</c>); null when not given.</summary>
    public string? Expected { get; }

    /// <summary>The run of the expectations (<c>--run</c>); null when not given.</summary>
    public string? Run { get; }

    /// <summary>The manifest the run was given (<c>--manifest</c>); null when not given.</summary>
    public string? Manifest { get; }

    /// <summary>The template the run was given (<c>--template</c>); null when not given.</summary>
    public string? Template { get; }

    /// <summary>A Python with pycocotools (<c>--python</c>); null when the step is not asked for.</summary>
    public string? Python { get; }

    /// <summary>Which archives a run downloads.</summary>
    public VisionLiveImages Images { get; private set; } = VisionLiveImages.All;

    /// <summary>How many shards' images are checked whole.</summary>
    public int Sample { get; private set; } = DEFAULT_SAMPLE;

    /// <summary>The options of a run as given: what is not given is the controller's default.</summary>
    public VisionOptionsData Options { get; private set; } = new();

    /// <summary>The job <c>fetch</c> fetches; null for every other verb.</summary>
    public Guid? Job { get; private set; }

    #endregion
}
