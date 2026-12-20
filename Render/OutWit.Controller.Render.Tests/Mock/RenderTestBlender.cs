using System.Globalization;
using System.Text.RegularExpressions;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// A node's Blender, played without a Blender: it reads from the command line of
/// <c>Render.FrameBatch.Annotated</c> which device the controller asks for, picks the backend as the controller's
/// Python does (the first of OptiX, CUDA, HIP and Metal the node has, or the one asked for, else the CPU), and
/// does on it what the test says. A frame it renders is the fixture of its name, so the same frames are the same
/// files on every device. The command line that builds the benchmark's scene leaves an empty scene file.
/// </summary>
internal sealed class RenderTestBlender
{
    #region Constants

    /// <summary>
    /// The frames' width and height: the fixtures'.
    /// </summary>
    public const int SIZE = 64;

    /// <summary>
    /// How an attempt that asks for no device is listed in <see cref="Attempts"/>.
    /// </summary>
    public const string PROBE = "probe";

    private const string DEFAULT_EXR = "rig-64-linux.exr";

    private const string FORCED_CPU = "Forced CPU fallback";

    private static readonly Regex TRY_LIST = new(@"for backend in \[(?<list>[^\]]*)\]:", RegexOptions.Compiled);

    private static readonly Regex OUTPUT = new("-o \"(?<base>[^\"]*)\"", RegexOptions.Compiled);

    private static readonly Regex RANGE = new(@"-s (?<first>\d+) -e (?<last>\d+) -a$", RegexOptions.Compiled);

    private static readonly Regex SCENE_SCRIPT = new("--python \"(?<path>[^\"]*)\"$", RegexOptions.Compiled);

    private static readonly RenderDevice[] CANDIDATES = [RenderDevice.OPTIX, RenderDevice.CUDA, RenderDevice.HIP, RenderDevice.METAL];

    #endregion

    #region Fields

    private readonly Dictionary<RenderDevice, RenderTestBlenderOutcome> m_devices;

    private readonly Dictionary<int, string> m_exrs;

    #endregion

    #region Constructors

    /// <summary>
    /// A node's Blender.
    /// </summary>
    /// <param name="devices">What each backend the node has does, the CPU among them (it renders when not named).</param>
    /// <param name="exrs">The EXR fixture of a frame; <c>rig-64-linux.exr</c> for one not named.</param>
    public RenderTestBlender(Dictionary<RenderDevice, RenderTestBlenderOutcome> devices, Dictionary<int, string>? exrs = null)
    {
        m_devices = devices;
        m_exrs = exrs ?? [];
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs a command line (<see cref="BlenderCall"/>).
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="cancellationToken">Not looked at.</param>
    /// <returns>The exit code, the standard output and the standard error.</returns>
    public Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(string args, CancellationToken cancellationToken)
    {
        var script = SCENE_SCRIPT.Match(args);
        if (script.Success)
        {
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(script.Groups["path"].Value)!, "scene.blend"), string.Empty);
            Scenes++;
            return Task.FromResult((0, string.Empty, string.Empty));
        }

        var asked = Asked(args);
        Attempts.Add(asked?.ToString() ?? PROBE);

        var backend = Select(asked);
        var outcome = m_devices.GetValueOrDefault(backend, RenderTestBlenderOutcome.Renders);
        var exrBase = OUTPUT.Match(args).Groups["base"].Value;
        var range = RANGE.Match(args);
        var first = int.Parse(range.Groups["first"].Value, CultureInfo.InvariantCulture);
        var last = int.Parse(range.Groups["last"].Value, CultureInfo.InvariantCulture);
        Chunks.Add(last - first + 1);

        var available = asked == RenderDevice.CPU ? string.Empty : string.Join(",", CANDIDATES.Where(m_devices.ContainsKey));
        var markers = $"{BlenderInvocationParser.AVAILABLE_BACKENDS_PREFIX}{available}\n{BlenderInvocationParser.SELECTED_BACKEND_PREFIX}{backend}\n";
        var pinned = $"{RenderAnnotatedCommandLine.SIZE_MARKER}{SIZE}x{SIZE}\n{RenderAnnotatedCommandLine.BLENDER_MARKER}5.1.0\n";

        switch (outcome)
        {
            case RenderTestBlenderOutcome.Crashes:
                File.WriteAllBytes($"{exrBase}{first:D4}.exr", [1, 2, 3]);
                return Task.FromResult((11, markers + pinned, "Error: the device was lost"));
            case RenderTestBlenderOutcome.Aborts:
                return Task.FromResult((134, string.Empty, string.Empty));
            case RenderTestBlenderOutcome.OutOfMemory:
                return Task.FromResult((1, markers + pinned, "Error: Out of memory in device queue"));
            case RenderTestBlenderOutcome.RefusesLayers:
                return Task.FromResult((RenderAnnotatedCommandLine.REFUSED_EXIT_CODE, Refused(markers, RenderAnnotatedCommandLine.REFUSED_LAYERS), string.Empty));
            case RenderTestBlenderOutcome.RefusesDevice:
                return Task.FromResult((RenderAnnotatedCommandLine.REFUSED_EXIT_CODE, Refused(markers, RenderAnnotatedCommandLine.REFUSED_DEVICE), string.Empty));
            case RenderTestBlenderOutcome.ReportsADeviceError:
                Write(exrBase, first, last);
                return Task.FromResult((0, markers + pinned, $"Illegal address in CUDA queue enqueue\n\n{BlenderInvocationParser.DEVICE_ERROR_MARKER}:\n"));
            case RenderTestBlenderOutcome.Stalls:
                return Task.FromResult((BlenderProcess.STALLED_EXIT_CODE, markers + pinned, string.Empty));
            case RenderTestBlenderOutcome.LosesAFrame:
                Write(exrBase, first, last - 1);
                return Task.FromResult((0, markers + pinned, string.Empty));
            default:
                Write(exrBase, first, last);
                return Task.FromResult((0, markers + pinned, string.Empty));
        }
    }

    #endregion

    #region Tools

    private static RenderDevice? Asked(string args)
    {
        if (args.Contains(FORCED_CPU, StringComparison.Ordinal))
            return RenderDevice.CPU;

        // The script probes every candidate for its report, then tries its list: one backend when it is forced.
        var lists = TRY_LIST.Matches(args);
        Assert.That(lists, Has.Count.EqualTo(2), "the command line carries the device probe and its try-list");
        var backends = CANDIDATES.Where(candidate => lists[1].Groups["list"].Value.Contains(candidate.ToString(), StringComparison.Ordinal)).ToList();
        return backends.Count == 1 ? backends[0] : null;
    }

    private RenderDevice Select(RenderDevice? asked)
    {
        foreach (var candidate in CANDIDATES)
        {
            if (m_devices.ContainsKey(candidate) && (asked == null || asked == candidate))
                return candidate;
        }

        return RenderDevice.CPU;
    }

    private void Write(string exrBase, int first, int last)
    {
        var pngDir = Path.Combine(Path.GetDirectoryName(exrBase)!, RenderAnnotatedCommandLine.PNG_FOLDER);
        for (var frame = first; frame <= last; frame++)
        {
            File.WriteAllBytes($"{exrBase}{frame:D4}.exr", RenderAnnotationFixtures.Read(m_exrs.GetValueOrDefault(frame, DEFAULT_EXR)));
            File.WriteAllBytes(
                Path.Combine(pngDir, $"{RenderAnnotatedCommandLine.PNG_PREFIX}{frame:D4}.png"),
                RenderTestPng.Build(SIZE, SIZE, before: RenderTestPng.BLENDER_CHUNKS, salt: frame));
        }
    }

    private static string Refused(string markers, string what)
    {
        return $"{markers}{RenderAnnotatedCommandLine.REFUSED_MARKER}{what}\n";
    }

    #endregion

    #region Properties

    /// <summary>
    /// The device each render asked for, in order: <see cref="PROBE"/>, or the backend forced.
    /// </summary>
    public List<string> Attempts { get; } = [];

    /// <summary>
    /// The frames of each render, in order.
    /// </summary>
    public List<int> Chunks { get; } = [];

    /// <summary>
    /// The scenes built.
    /// </summary>
    public int Scenes { get; private set; }

    #endregion
}
