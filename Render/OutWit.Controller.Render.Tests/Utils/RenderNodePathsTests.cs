using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// <c>Render.ValidateBlend</c> names a file relative to the scene or by its name alone, never by a path
/// of the node that validated it.
/// </summary>
[TestFixture]
public sealed class RenderNodePathsTests
{
    #region Scrub Tests

    [TestCase(
        "Image dependency 'Wood' is missing at '/home/runner/work/_temp/blobs/ab12/textures/wood.png'.",
        "Image dependency 'Wood' is missing at 'wood.png'.")]
    [TestCase(
        @"Image dependency 'Wood' is missing at 'C:\Users\Jane Doe\AppData\Local\Temp\blobs\wood.png'.",
        "Image dependency 'Wood' is missing at 'wood.png'.")]
    [TestCase(
        "Scene uses external font 'Serif' from 'C:/Users/Jane Doe/fonts/serif.ttf'.",
        "Scene uses external font 'Serif' from 'serif.ttf'.")]
    [TestCase(
        @"Volume dependency 'Smoke' is missing at '\\fileserver\share\vdb\smoke_0001.vdb'.",
        "Volume dependency 'Smoke' is missing at 'smoke_0001.vdb'.")]
    [TestCase(
        "Fluid domain 'Domain' uses external cache directory '/tmp/cache_fluid_1a2b', which is not portable to remote nodes.",
        "Fluid domain 'Domain' uses external cache directory 'cache_fluid_1a2b', which is not portable to remote nodes.")]
    [TestCase(
        "Scene uses external image asset 'Wood' from '/Users/jane doe/Library/wood.png'.",
        "Scene uses external image asset 'Wood' from 'wood.png'.")]
    public void AbsolutePathsBecomeTheirFileNameTest(string text, string expected)
    {
        Assert.That(RenderNodePaths.Scrub(text, null), Is.EqualTo(expected));
    }

    [TestCase("Image dependency 'Wood' is missing at '//textures/wood.png'.")]
    [TestCase("Geometry cache 'Rock' is not yet portable to remote rendering in the current v1 flow. Attach its Alembic/USD cache and re-submit.")]
    [TestCase("Rigid body simulation requires baked simulation data before remote rendering.")]
    [TestCase("See https://docs.blender.org/manual/en/latest/ for drivers.")]
    [TestCase("Particle simulation 'Rain' (particle system 'Drops') is not yet portable.")]
    [TestCase("Use ./relative/path and ../up/one and ~/config freely.")]
    [TestCase("")]
    public void TextWithoutMachinePathsIsUnchangedTest(string text)
    {
        Assert.That(RenderNodePaths.Scrub(text, null), Is.EqualTo(text));
    }

    [Test]
    public void PathsInTheScenesFolderBecomeSceneRelativeTest()
    {
        var sceneFolder = Path.Combine(Path.GetTempPath(), "outwit scene folder");
        var scene = Path.Combine(sceneFolder, "scene.blend");
        var inside = Path.Combine(sceneFolder, "textures", "wood.png");

        var scrubbed = RenderNodePaths.Scrub($"Image dependency 'Wood' is missing at '{inside}'.", scene);

        Assert.That(scrubbed, Is.EqualTo("Image dependency 'Wood' is missing at '//textures/wood.png'."));
    }

    [Test]
    public void BlenderErrorOutputNamesNoFolderTest()
    {
        var sceneFolder = Path.Combine(Path.GetTempPath(), "outwit-node", "blobs");
        var scene = Path.Combine(sceneFolder, "3f2a.blend");
        var script = Path.Combine(Path.GetTempPath(), "outwit_validate_blend_0c1d.py");
        var stderr = $"Error: Cannot read file \"{scene}\": File format is not supported\n"
                     + $"  File \"{script}\", line 12\n"
                     + "Warning: Unable to find the Python binary";

        var scrubbed = RenderNodePaths.Scrub(stderr, scene);

        Assert.That(scrubbed, Does.Not.Contain(Path.GetTempPath().TrimEnd('/', '\\')));
        Assert.That(scrubbed, Does.Not.Contain("outwit-node"));
        Assert.That(scrubbed, Does.Contain("\"//3f2a.blend\""));
        Assert.That(scrubbed, Does.Contain("\"outwit_validate_blend_0c1d.py\""));
        Assert.That(scrubbed, Does.Contain("Warning: Unable to find the Python binary"));
    }

    [Test]
    public void ListsAreScrubbedMessageByMessageTest()
    {
        var scrubbed = RenderNodePaths.Scrub(["at '/a/b/one.png'.", "fine", @"at 'D:\x\two.png'."], null);

        Assert.That(scrubbed, Is.EqualTo(new[] { "at 'one.png'.", "fine", "at 'two.png'." }));
    }

    #endregion

    #region Python Tests

    [Test]
    public void DisplayPathPythonDefinesTheHelperTest()
    {
        var lines = RenderNodePaths.BuildDisplayPathPython();

        Assert.That(lines[0], Is.EqualTo("import bpy, os, re"));
        Assert.That(lines, Does.Contain("def display_path(path):"));
        Assert.That(lines, Does.Contain("    if text.startswith('//'):"));
        Assert.That(lines, Does.Contain("        return '//' + text[2:].replace('\\\\', '/')"));
        Assert.That(lines, Does.Contain("            return '//' + relative.replace(os.sep, '/')"));
        Assert.That(lines, Does.Contain("    parts = [part for part in re.split(r'[\\\\/]+', text) if part]"));
        Assert.That(lines[^1], Is.EqualTo("    return parts[-1] if parts else ''"));
    }

    #endregion
}
