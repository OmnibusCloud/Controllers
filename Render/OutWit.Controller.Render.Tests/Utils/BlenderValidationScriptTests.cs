using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The validation script of <c>Render.ValidateBlend</c> without Blender: every path a message names goes
/// through <c>display_path</c>, the inventory's lines are there, and the payload is read into the
/// inventory fields with no path of the node left. What Blender makes of the script is held by the
/// render-blender workflow.
/// </summary>
[TestFixture]
public sealed class BlenderValidationScriptTests
{
    #region Constants

    private static readonly Regex PLACEHOLDER = new(@"\{([^{}]+)\}", RegexOptions.Compiled);

    #endregion

    #region Script Tests

    [Test]
    public void EveryMessagePathGoesThroughDisplayPathTest()
    {
        var lines = BuildScript();
        var offenders = new List<string>();

        foreach (var line in lines.Where(me => me.Contains("add_unique(issues, f") || me.Contains("add_unique(warnings, f")))
        {
            foreach (Match match in PLACEHOLDER.Matches(line))
            {
                var expression = match.Groups[1].Value;
                if (expression.StartsWith("display_path(", StringComparison.Ordinal))
                    continue;

                // Names of the scene's own data blocks, never paths.
                if (expression.EndsWith(".name", StringComparison.Ordinal) || expression is "strip_name" or "property_name")
                    continue;

                offenders.Add($"{expression} in: {line.Trim()}");
            }
        }

        Assert.That(offenders, Is.Empty, "A message interpolates something that may be a path of the node.");
        Assert.That(lines.Count(me => me.Contains("{display_path(", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(20));
    }

    [Test]
    public void ScriptDefinesDisplayPathBeforeItsChecksTest()
    {
        var lines = BuildScript().ToList();

        var helper = lines.IndexOf("def display_path(path):");
        var firstUse = lines.FindIndex(me => me.Contains("display_path(resolved_", StringComparison.Ordinal));

        Assert.That(helper, Is.GreaterThanOrEqualTo(0));
        Assert.That(firstUse, Is.GreaterThan(helper));
    }

    [Test]
    public void ScriptTakesTheInventoryBeforeThePayloadTest()
    {
        var lines = BuildScript().ToList();

        var inventory = lines.IndexOf($"    {BlenderValidationInventoryScript.PAYLOAD_VARIABLE} = _outwit_inventory()");
        var payload = lines.FindIndex(me => me.StartsWith("payload = {'isValid'", StringComparison.Ordinal));
        var update = lines.IndexOf($"payload.update({BlenderValidationInventoryScript.PAYLOAD_VARIABLE})");
        var start = lines.IndexOf($"print('{BlenderValidationScript.START_MARKER}')");

        Assert.That(inventory, Is.GreaterThan(0));
        Assert.That(payload, Is.GreaterThan(inventory));
        Assert.That(update, Is.EqualTo(payload + 1));
        Assert.That(start, Is.EqualTo(update + 1));
    }

    [Test]
    public void ScriptNamesWhatLabelsDoNotFollowBeforeTheInventoryTest()
    {
        var lines = BuildScript().ToList();

        var sources = lines.IndexOf($"{BlenderValidationLabelsScript.SOURCES_VARIABLE} = []");
        var call = lines.IndexOf("    _outwit_label_warnings()");
        var inventory = lines.IndexOf("def _outwit_inventory():");
        var messages = BlenderValidationLabelsScript.BuildScript().Where(me => me.Contains("add_unique(", StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(sources, Is.GreaterThan(0));
            Assert.That(call, Is.GreaterThan(sources));
            Assert.That(lines[call - 1], Is.EqualTo("try:"), "what cannot be read never fails the validation");
            Assert.That(inventory, Is.GreaterThan(call), "the inventory takes the sources it leaves");
            Assert.That(messages, Has.Count.EqualTo(5), "the lens, the shutter, the copies, the half-transparent, and that they could not be read");
            Assert.That(messages, Has.All.Contains("add_unique(warnings, "), "warnings only: the scene renders as it is");
            Assert.That(messages, Has.All.Contains(BlenderValidationLabelsScript.SUBJECT));
        });
    }

    [Test]
    public void ScriptWalksTheDriversBeforeTheInventoryTest()
    {
        var lines = BuildScript().ToList();

        var walk = lines.IndexOf("def _outwit_drivers():");
        var call = lines.IndexOf("    _outwit_early_drivers()");
        var inventory = lines.IndexOf("def _outwit_inventory():");
        var messages = BlenderValidationDriversScript.BuildScript().Where(me => me.Contains("add_unique(", StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(walk, Is.GreaterThan(0));
            Assert.That(call, Is.GreaterThan(walk));
            Assert.That(lines[call - 1], Is.EqualTo("try:"), "what cannot be read never fails the validation");
            Assert.That(inventory, Is.GreaterThan(call), "the inventory walks the drivers with the same lines");
            Assert.That(messages, Has.Count.EqualTo(2), "the property, and that they could not be found out");
            Assert.That(messages, Has.All.Contains("add_unique(warnings, "), "warnings only: the scene renders");
            Assert.That(messages, Has.All.Contains(BlenderValidationDriversScript.SUBJECT));
        });
    }

    [Test]
    public void InventoryReadsTheFieldsVisionNeedsTest()
    {
        var text = string.Join("\n", BlenderValidationDriversScript.BuildScript().Concat(BlenderValidationInventoryScript.BuildScript()));

        Assert.That(text, Does.Contain("'passIndex': int(obj.pass_index)"));
        Assert.That(text, Does.Contain("'hideRender': bool(obj.hide_render)"));
        Assert.That(text, Does.Contain("sorted(inventory_scene.objects, key=lambda item: item.name)"));
        Assert.That(text, Does.Contain($"sorted(objects + {BlenderValidationLabelsScript.SOURCES_VARIABLE}, key=lambda item: item['name'])"));
        Assert.That(text, Does.Contain("str(getattr(driver, 'type', '')) == 'SCRIPTED'"));
        Assert.That(text, Does.Contain("bool(getattr(driver, 'is_simple_expression', False))"));
        Assert.That(text, Does.Contain("if bool(getattr(layer, 'use', True))"));
        Assert.That(text, Does.Contain("    settings = inventory_scene.render\n    engine = str(settings.engine)\n"));
        Assert.That(text, Does.Contain("'sceneEngine': engine"));
        Assert.That(text, Does.Contain("'objects', 'meshes'"));
        Assert.That(text, Does.Contain("'node_groups'"));
        Assert.That(text, Does.Contain("'shape_keys'"));
    }

    [Test]
    public void InventoryReadsTheScenesSettingsTest()
    {
        var text = string.Join("\n", BlenderValidationInventoryScript.BuildScript());

        Assert.Multiple(() =>
        {
            Assert.That(text, Does.Contain("'frameStart': int(inventory_scene.frame_start)"));
            Assert.That(text, Does.Contain("'frameEnd': int(inventory_scene.frame_end)"));
            Assert.That(text, Does.Contain("'frameStep': int(inventory_scene.frame_step)"));
            Assert.That(text, Does.Contain("'resolutionX': int(settings.resolution_x)"));
            Assert.That(text, Does.Contain("'resolutionY': int(settings.resolution_y)"));
            Assert.That(text, Does.Contain("'resolutionPercentage': int(settings.resolution_percentage)"));
            Assert.That(text, Does.Contain("'cyclesSamples': int(samples) if samples is not None else None"));
        });
    }

    [Test]
    public void InventoryReadsCyclesSamplesOnlyForCyclesTest()
    {
        var lines = BlenderValidationInventoryScript.BuildScript().ToList();

        var engine = lines.IndexOf("    engine = str(settings.engine)");
        var cycles = lines.IndexOf("    cycles = getattr(inventory_scene, 'cycles', None) if engine == 'CYCLES' else None");
        var samples = lines.IndexOf("    samples = getattr(cycles, 'samples', None) if cycles is not None else None");
        var result = lines.FindIndex(me => me.StartsWith("    return {'objects': objects", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(engine, Is.GreaterThan(0));
            Assert.That(cycles, Is.EqualTo(engine + 1), "the samples are read from the scene's Cycles settings only when the engine is Cycles");
            Assert.That(samples, Is.EqualTo(cycles + 1));
            Assert.That(result, Is.EqualTo(samples + 1));
        });
    }

    [Test]
    public void InventoryLinesAreOneFunctionThatNeverFailsTheValidationTest()
    {
        var lines = BlenderValidationInventoryScript.BuildScript().ToList();

        var function = lines.IndexOf("def _outwit_inventory():");
        var call = lines.IndexOf("try:", function);

        Assert.Multiple(() =>
        {
            Assert.That(function, Is.GreaterThanOrEqualTo(0));
            Assert.That(call, Is.GreaterThan(function));
            Assert.That(lines.Skip(function + 1).Take(call - function - 1), Has.All.StartsWith("    "), "every line between the function and its call is the function's");
            Assert.That(lines[call + 1], Is.EqualTo($"    {BlenderValidationInventoryScript.PAYLOAD_VARIABLE} = _outwit_inventory()"));
            Assert.That(lines[call + 2], Does.StartWith("except Exception"));
        });
    }

    #endregion

    #region Parse Tests

    [Test]
    public void ParseReadsTheInventoryTest()
    {
        var payload = new
        {
            isValid = true,
            issues = Array.Empty<string>(),
            warnings = Array.Empty<string>(),
            objects = new object[]
            {
                new { name = "Cube", type = "MESH", passIndex = 1, hideRender = false },
                new { name = "Hidden", type = "MESH", passIndex = 3, hideRender = true },
                new { name = "Sun", type = "LIGHT", passIndex = 0, hideRender = false }
            },
            scriptedDrivers = new[] { "objects[\"Sphere\"].location[2]" },
            renderedViewLayers = new[] { "ViewLayer", "Second" },
            sceneEngine = "CYCLES",
            frameStart = 5,
            frameEnd = 250,
            frameStep = 2,
            resolutionX = 1920,
            resolutionY = 1080,
            resolutionPercentage = 50,
            cyclesSamples = 128
        };

        var result = Parse(JsonSerializer.Serialize(payload), "/work/scene.blend");

        Assert.That(result.IsValid, Is.True);
        Assert.That((result.FrameStart, result.FrameEnd, result.FrameStep), Is.EqualTo(((int?)5, (int?)250, (int?)2)));
        Assert.That((result.ResolutionX, result.ResolutionY, result.ResolutionPercentage), Is.EqualTo(((int?)1920, (int?)1080, (int?)50)));
        Assert.That(result.CyclesSamples, Is.EqualTo(128));
        Assert.That(result.Objects.Select(me => (me.Name, me.Type, me.PassIndex, me.HideRender)), Is.EqualTo(new[]
        {
            ("Cube", "MESH", 1, false),
            ("Hidden", "MESH", 3, true),
            ("Sun", "LIGHT", 0, false)
        }));
        Assert.That(result.ScriptedDrivers, Is.EqualTo(new[] { "objects[\"Sphere\"].location[2]" }));
        Assert.That(result.RenderedViewLayers, Is.EqualTo(new[] { "ViewLayer", "Second" }));
        Assert.That(result.SceneEngine, Is.EqualTo("CYCLES"));
    }

    [Test]
    public void ParseOfAnOldPayloadLeavesTheInventoryEmptyTest()
    {
        var result = Parse("{\"isValid\": false, \"issues\": [\"Rigid body simulation requires baked simulation data before remote rendering.\"], \"warnings\": []}", "/work/scene.blend");

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Issues, Has.Count.EqualTo(1));
        Assert.That(result.Objects, Is.Empty);
        Assert.That(result.ScriptedDrivers, Is.Empty);
        Assert.That(result.RenderedViewLayers, Is.Empty);
        Assert.That(result.SceneEngine, Is.Null);
        Assert.That(new[] { result.FrameStart, result.FrameEnd, result.FrameStep, result.ResolutionX, result.ResolutionY, result.ResolutionPercentage, result.CyclesSamples },
            Has.All.Null, "a payload without the scene's settings leaves them unknown");
    }

    [Test]
    public void ParseOfAnotherEngineLeavesTheSamplesUnknownTest()
    {
        var result = Parse("{\"isValid\": true, \"issues\": [], \"warnings\": [], \"sceneEngine\": \"BLENDER_EEVEE_NEXT\", \"frameStart\": 1, \"frameEnd\": 48,"
                           + " \"frameStep\": 1, \"resolutionX\": 640, \"resolutionY\": 480, \"resolutionPercentage\": 100, \"cyclesSamples\": null}", "/work/scene.blend");

        Assert.Multiple(() =>
        {
            Assert.That(result.SceneEngine, Is.EqualTo("BLENDER_EEVEE_NEXT"));
            Assert.That((result.FrameStart, result.FrameEnd, result.FrameStep), Is.EqualTo(((int?)1, (int?)48, (int?)1)));
            Assert.That((result.ResolutionX, result.ResolutionY, result.ResolutionPercentage), Is.EqualTo(((int?)640, (int?)480, (int?)100)));
            Assert.That(result.CyclesSamples, Is.Null);
        });
    }

    [Test]
    public void ParseLeavesASettingThatIsNoInt32UnknownTest()
    {
        var result = Parse("{\"isValid\": true, \"issues\": [], \"warnings\": [], \"frameStart\": \"1\", \"frameEnd\": 1.5, \"frameStep\": 4294967296, \"resolutionX\": 640}", "/work/scene.blend");

        Assert.Multiple(() =>
        {
            Assert.That(new[] { result.FrameStart, result.FrameEnd, result.FrameStep }, Has.All.Null);
            Assert.That(result.ResolutionX, Is.EqualTo(640));
        });
    }

    [Test]
    public void ParseLeavesNoPathOfTheNodeInTheMessagesTest()
    {
        var sceneFolder = Path.Combine(Path.GetTempPath(), "outwit-node-blobs");
        var scene = Path.Combine(sceneFolder, "scene.blend");
        var payload = new
        {
            isValid = false,
            issues = new[] { $"Image dependency 'Wood' is missing at '{Path.Combine(sceneFolder, "textures", "wood.png")}'." },
            warnings = new[] { "Scene uses external font 'Serif' from '/home/someone/fonts/serif.ttf'." }
        };

        var result = Parse(JsonSerializer.Serialize(payload), scene);

        Assert.That(result.Issues, Is.EqualTo(new[] { "Image dependency 'Wood' is missing at '//textures/wood.png'." }));
        Assert.That(result.Warnings, Is.EqualTo(new[] { "Scene uses external font 'Serif' from 'serif.ttf'." }));
    }

    [Test]
    public void FailedValidationNamesNeitherTheSceneFileNorItsFolderTest()
    {
        var sceneFolder = Path.Combine(Path.GetTempPath(), "outwit-node-blobs");
        var scene = Path.Combine(sceneFolder, "scene.blend");

        var result = BlenderValidationScript.ParseResult(
            scene, 1, string.Empty, $"Error: Cannot read file '{scene}': File format is not supported", NullLogger.Instance);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Issues, Has.Count.EqualTo(1));
        Assert.That(result.Issues[0], Does.StartWith("Blender could not validate the scene: "));
        Assert.That(result.Issues[0], Does.Not.Contain(sceneFolder));
        Assert.That(result.Issues[0], Does.Contain("'//scene.blend'"));
    }

    #endregion

    #region Tools

    private static IReadOnlyList<string> BuildScript()
    {
        return BlenderValidationScript.BuildScript(Path.Combine(Path.GetTempPath(), $"outwit_no_scene_{Guid.NewGuid():N}.blend"));
    }

    private static RenderValidateBlendData Parse(string json, string scene)
    {
        var stdout = $"Read blend\n{BlenderValidationScript.START_MARKER}\n{json}\n{BlenderValidationScript.END_MARKER}\n";
        return BlenderValidationScript.ParseResult(scene, 0, stdout, string.Empty, NullLogger.Instance);
    }

    #endregion
}
