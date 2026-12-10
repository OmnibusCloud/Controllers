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
                if (expression.EndsWith(".name", StringComparison.Ordinal) || expression == "strip_name")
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
    public void InventoryReadsTheFieldsVisionNeedsTest()
    {
        var lines = BlenderValidationInventoryScript.BuildScript();
        var text = string.Join("\n", lines);

        Assert.That(text, Does.Contain("'passIndex': int(obj.pass_index)"));
        Assert.That(text, Does.Contain("'hideRender': bool(obj.hide_render)"));
        Assert.That(text, Does.Contain("sorted(inventory_scene.objects, key=lambda item: item.name)"));
        Assert.That(text, Does.Contain("str(getattr(driver, 'type', '')) != 'SCRIPTED'"));
        Assert.That(text, Does.Contain("bool(getattr(driver, 'is_simple_expression', False))"));
        Assert.That(text, Does.Contain("if bool(getattr(layer, 'use', True))"));
        Assert.That(text, Does.Contain("'sceneEngine': str(inventory_scene.render.engine)"));
        Assert.That(text, Does.Contain("'objects', 'meshes'"));
        Assert.That(text, Does.Contain("'node_groups'"));
        Assert.That(text, Does.Contain("'shape_keys'"));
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
            sceneEngine = "CYCLES"
        };

        var result = Parse(JsonSerializer.Serialize(payload), "/work/scene.blend");

        Assert.That(result.IsValid, Is.True);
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
