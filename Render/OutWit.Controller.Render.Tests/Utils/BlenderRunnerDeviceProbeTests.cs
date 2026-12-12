using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The device probe of <c>Render.RuntimeDiagnostics</c> and the preflights (their benchmarks included), run
/// by the Blender the controller pins through the controller's own command line
/// (<see cref="BlenderRunner.BuildDeviceProbeArgs"/>): it must exit 0 and print the three backend markers,
/// and the diagnostics read from them must name a backend. Before Render 1.24.1 the probe's script used
/// <c>scene</c> without binding it, and every run ended with a <c>NameError</c> and exit code 1.
///
/// It runs only where the render-blender workflow asks for it: <c>OUTWIT_RENDER_DEVICE_PROBE</c> set to 1
/// (without it every case is ignored and no Blender starts). A runner's GPU, when Cycles finds one, may be
/// the selected backend: the cases hold the probe's run, not which backend it picks.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class BlenderRunnerDeviceProbeTests
{
    #region Constants

    private const string PROBE_VARIABLE = "OUTWIT_RENDER_DEVICE_PROBE";

    private const string PROBE_FAILED_LOG = "device diagnostics probe failed";

    private const int STDERR_TAIL = 4000;

    private static readonly TimeSpan BLENDER_TIMEOUT = TimeSpan.FromMinutes(10);

    private static readonly string[] GPU_BACKENDS = ["OPTIX", "CUDA", "HIP", "METAL"];

    #endregion

    #region Fields

    private BlenderRunner m_runner = null!;

    private RenderCapturingLogger m_logger = null!;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        if (Environment.GetEnvironmentVariable(PROBE_VARIABLE) != "1")
            Assert.Ignore($"{PROBE_VARIABLE} is not 1: only the render-blender workflow runs the device probe.");

        var solutionRoot = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(solutionRoot, Is.Not.Null, "The solution root was not found.");

        var blenderDir = RenderTestAssetPaths.ResolveBlenderDir(solutionRoot!);
        Assert.That(blenderDir, Is.Not.Null, "This platform has no packaged Blender.");

        m_logger = new RenderCapturingLogger();
        m_runner = new BlenderRunner(blenderDir!, m_logger);
        Assert.That(m_runner.IsAvailable, Is.True, $"No Blender under {blenderDir}.");
    }

    #endregion

    #region Tests

    [Test]
    public async Task DeviceProbeExitsZeroWithTheBackendMarkersTest()
    {
        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);

        var result = await m_runner.RunDeviceProbeAsync(timeout.Token);
        var available = BlenderInvocationParser.ParseMarker(result.Stdout, BlenderInvocationParser.AVAILABLE_BACKENDS_PREFIX);
        var selected = BlenderInvocationParser.ParseMarker(result.Stdout, BlenderInvocationParser.SELECTED_BACKEND_PREFIX);
        var message = BlenderInvocationParser.ParseMarker(result.Stdout, BlenderInvocationParser.SELECTION_MESSAGE_PREFIX);

        TestContext.Out.WriteLine($"exit code: {result.ExitCode}");
        TestContext.Out.WriteLine($"{BlenderInvocationParser.AVAILABLE_BACKENDS_PREFIX}{available}");
        TestContext.Out.WriteLine($"{BlenderInvocationParser.SELECTED_BACKEND_PREFIX}{selected}");
        TestContext.Out.WriteLine($"{BlenderInvocationParser.SELECTION_MESSAGE_PREFIX}{message}");

        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.EqualTo(0),
                $"The device probe failed. stderr:\n{BlenderInvocationParser.Tail(result.Stderr, STDERR_TAIL)}");
            Assert.That(result.Stderr, Does.Not.Contain("Traceback"), "The probe's script raised.");
            Assert.That(available, Is.Not.Null, "No available-backends marker.");
            Assert.That(selected, Is.Not.Null.And.Not.Empty, "No selected-backend marker.");
            Assert.That(message, Is.Not.Null.And.Not.Empty, "No selection-message marker.");
            Assert.That(result.SelectedRenderBackend, Is.Not.Null, $"The selected backend '{selected}' is no render device.");
            Assert.That(m_logger.Lines, Has.None.Contains(PROBE_FAILED_LOG));
        });
    }

    [Test]
    public async Task DeviceDiagnosticsNameTheSelectedBackendTest()
    {
        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);

        var diagnostics = await m_runner.GetDeviceDiagnosticsAsync(timeout.Token);

        Assert.Multiple(() =>
        {
            Assert.That(diagnostics.SelectedRenderBackend, Is.Not.Null, "The diagnostics name no backend.");
            Assert.That(diagnostics.SelectionMessage, Is.Not.Null.And.Not.Empty, "The diagnostics carry no selection message.");
            Assert.That(diagnostics.UsesGpuForRendering, Is.EqualTo(BlenderInvocationParser.IsGpuBackend(diagnostics.SelectedRenderBackend)));
            Assert.That(diagnostics.AvailableRenderBackends, Is.All.AnyOf(GPU_BACKENDS), "An available backend is a GPU backend.");
            Assert.That(m_logger.Lines, Has.None.Contains(PROBE_FAILED_LOG));
        });
    }

    #endregion
}
