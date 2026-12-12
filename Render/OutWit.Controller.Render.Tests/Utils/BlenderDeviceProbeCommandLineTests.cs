using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The device probe of <c>Render.RuntimeDiagnostics</c> and the preflights runs the Cycles device
/// configuration as the only script of a Blender with no scene, in a bare <c>exec</c>: nothing binds
/// <c>bpy</c> or <c>scene</c> before it, so the configuration's lines must bind both before they use them.
/// What the pinned Blender makes of the probe is held by <see cref="BlenderRunnerDeviceProbeTests"/> in the
/// render-blender workflow.
/// </summary>
[TestFixture]
public sealed class BlenderDeviceProbeCommandLineTests
{
    #region Constants

    private const string EXEC_PREFIX = "--python-expr \"exec(";

    private const string EXEC_SUFFIX = ")\"";

    private static readonly Regex SCENE_DEFINITION = new(@"^scene\s*=\s*bpy\.context\.scene$", RegexOptions.Compiled);

    private static readonly Regex SCENE_USE = new(@"\bscene\.", RegexOptions.Compiled);

    private static readonly Regex BPY_IMPORT = new(@"^import\s+bpy\b", RegexOptions.Compiled);

    private static readonly Regex BPY_USE = new(@"\bbpy\.", RegexOptions.Compiled);

    #endregion

    #region Probe Tests

    [Test]
    public void DeviceProbeCommandLineDefinesSceneBeforeUsingItTest()
    {
        var args = BlenderRunner.BuildDeviceProbeArgs();
        var script = ReadExecScript(args);

        Assert.Multiple(() =>
        {
            Assert.That(args, Does.StartWith("-b --disable-autoexec --python-exit-code 1 " + EXEC_PREFIX));
            Assert.That(args.Split(EXEC_PREFIX).Length, Is.EqualTo(2), "The probe runs one script.");
            Assert.That(script, Is.EqualTo(string.Join("\n", BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(RenderEngine.Cycles, null))));
        });

        AssertDefinedBeforeUse(script.Split('\n'));
    }

    [Test]
    public void DeviceProbeCommandLinePrintsEveryBackendMarkerTest()
    {
        var script = ReadExecScript(BlenderRunner.BuildDeviceProbeArgs());

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain($"print('{BlenderInvocationParser.AVAILABLE_BACKENDS_PREFIX}'"));
            Assert.That(script, Does.Contain($"print('{BlenderInvocationParser.SELECTED_BACKEND_PREFIX}'"));
            Assert.That(script, Does.Contain($"print('{BlenderInvocationParser.SELECTION_MESSAGE_PREFIX}'"));
        });
    }

    #endregion

    #region Configuration Tests

    [Test]
    public void DeviceConfigurationDefinesSceneBeforeUsingItTest(
        [Values] RenderEngine engine,
        [Values(null, "CPU", "OPTIX", "CUDA", "HIP", "METAL")] string? device)
    {
        // Every engine and device: a caller that runs the lines in a script of their own gets a working script.
        var forced = device == null ? (RenderDevice?)null : Enum.Parse<RenderDevice>(device);

        AssertDefinedBeforeUse(BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(engine, forced));
    }

    #endregion

    #region Tools

    private static void AssertDefinedBeforeUse(IReadOnlyList<string> lines)
    {
        var bpyImport = IndexOf(lines, BPY_IMPORT);
        var bpyUse = IndexOf(lines, BPY_USE);
        var sceneDefinition = IndexOf(lines, SCENE_DEFINITION);
        var sceneUse = IndexOf(lines, SCENE_USE);

        Assert.Multiple(() =>
        {
            Assert.That(bpyImport, Is.GreaterThanOrEqualTo(0), "The script imports bpy at its top level.");
            Assert.That(sceneDefinition, Is.GreaterThanOrEqualTo(0), "The script binds scene at its top level.");
            Assert.That(sceneUse, Is.GreaterThanOrEqualTo(0), "The script uses scene.");
            Assert.That(bpyImport, Is.LessThan(bpyUse), "bpy is imported before it is used.");
            Assert.That(bpyImport, Is.LessThan(sceneDefinition), "bpy is imported before scene is bound.");
            Assert.That(sceneDefinition, Is.LessThan(sceneUse), "scene is bound before it is used.");
        });
    }

    private static int IndexOf(IReadOnlyList<string> lines, Regex pattern)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            if (pattern.IsMatch(lines[i]))
                return i;
        }

        return -1;
    }

    /// <summary>
    /// The script of the command line's <c>--python-expr "exec('...')"</c>, read back from the Python string
    /// literal <see cref="BlenderRenderArgsBuilder.ToPythonStringLiteral"/> writes.
    /// </summary>
    private static string ReadExecScript(string args)
    {
        var start = args.IndexOf(EXEC_PREFIX, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), "The command line carries no exec script.");

        var index = start + EXEC_PREFIX.Length;
        Assert.That(args[index], Is.EqualTo('\''), "The script is a single-quoted Python literal.");
        index++;

        var script = new StringBuilder();
        while (index < args.Length && args[index] != '\'')
        {
            if (args[index] == '\\')
            {
                index++;
                script.Append(args[index] switch
                {
                    'n' => '\n',
                    '\\' => '\\',
                    '\'' => '\'',
                    var other => throw new AssertionException($"Unexpected escape \\{other} in the script literal.")
                });
            }
            else
            {
                script.Append(args[index]);
            }

            index++;
        }

        Assert.That(args.AsSpan(index + 1).StartsWith(EXEC_SUFFIX), Is.True, "The literal closes the exec call.");
        return script.ToString();
    }

    #endregion
}
