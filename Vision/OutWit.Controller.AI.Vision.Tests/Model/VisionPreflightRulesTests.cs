using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Model;

/// <summary>
/// The preflight refuses each rule of the template with its word on a fixture inventory (the engine, the view
/// layers, a scripted driver, an invalid manifest, an index the manifest does not map, an entry no object
/// uses, the options' ranges), warns about objects that share a <c>pass_index</c>, counts the inventory
/// by <c>pass_index</c> without naming an object, and counts the frames, chunks, copies and the bound of
/// the bytes from the options as resolved.
/// </summary>
[TestFixture]
public sealed class VisionPreflightRulesTests
{
    #region Runnable Tests

    [Test]
    public void ATemplateThatHoldsEveryRuleIsRunnableTest()
    {
        var preflight = Evaluate(Inventory(), Options());

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True);
            Assert.That(preflight.Refusals, Is.Empty);
            Assert.That(preflight.Inventory.Select(entry => (entry.PassIndex, entry.Objects)), Is.EqualTo(new[] { (1, 1), (2, 1), (3, 1) }));
            Assert.That((preflight.Categories, preflight.Instances), Is.EqualTo((2, 3)));
            Assert.That((preflight.Frames, preflight.Chunks, preflight.CopiesExpected), Is.EqualTo((64, 2, 1)));
            Assert.That(preflight.Options.BatchSize, Is.EqualTo(32));
            Assert.That(preflight.BytesUpperBound, Is.GreaterThan(64L * 16 * 12 * 3));
        });
    }

    [Test]
    public void NoObjectIsNamedTest()
    {
        var preflight = Evaluate(Inventory(), Options());
        var text = string.Join(" ", preflight.Refusals.Concat(preflight.Warnings).Select(refusal => refusal.Detail)) + preflight;

        Assert.That(text, Does.Not.Contain("Mug.001"));
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void EachRuleATemplateBreaksHasItsWordTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Words(Inventory(inventory => inventory.SceneEngine = "BLENDER_EEVEE_NEXT")), Is.EqualTo(new[] { VisionPreflightWords.ENGINE_NOT_CYCLES }));
            Assert.That(Words(Inventory(inventory => inventory.SceneEngine = null)), Is.EqualTo(new[] { VisionPreflightWords.ENGINE_NOT_CYCLES }), "an inventory of a Render before 1.24.0");
            Assert.That(Words(Inventory(inventory => inventory.RenderedViewLayers.Add("Second"))), Is.EqualTo(new[] { VisionPreflightWords.VIEW_LAYERS }));
            Assert.That(Words(Inventory(inventory => inventory.ScriptedDrivers.Add("location"))), Is.EqualTo(new[] { VisionPreflightWords.SCRIPTED_DRIVER }));
            Assert.That(Words(Inventory(inventory => inventory.Objects.Add(Object("Lamp", 9)))), Is.EqualTo(new[] { VisionPreflightWords.INDEX_UNMAPPED }));
            Assert.That(Words(Inventory(inventory => inventory.Objects.RemoveAt(2))), Is.EqualTo(new[] { VisionPreflightWords.CATEGORY_UNUSED }), "an instance no object carries");
            Assert.That(Words(Inventory(), Options(options => options.BatchSize = 100)), Is.EqualTo(new[] { VisionPreflightWords.BATCH_SIZE }));
            Assert.That(Words(Inventory(), Options(options => { options.ResolutionX = 2048; options.ResolutionY = 1024; })), Is.EqualTo(new[] { VisionPreflightWords.RESOLUTION }));
            Assert.That(Evaluate(Inventory(), null).Refusals.Select(refusal => refusal.Code), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }), "no options: no frame range");
        });
    }

    [Test]
    public void AnInvalidManifestIsRefusedWithItsWordTest()
    {
        var preflight = VisionPreflightRules.Evaluate(Inventory(), VisionManifestReader.Read("{\"schema\":\"vision-manifest/2\"}"u8), Options());

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Refusals.Select(refusal => refusal.Code), Is.EqualTo(new[] { VisionPreflightWords.MANIFEST_INVALID }));
            Assert.That(preflight.ManifestWord, Is.EqualTo(VisionManifestWords.KEYS));
        });
    }

    [Test]
    public void RenderedObjectsThatShareAPassIndexAreAWarningTest()
    {
        var preflight = Evaluate(Inventory(inventory =>
        {
            inventory.Objects.Add(Object("Mug.002", 1));
            inventory.Objects.Add(Object("Mug.003", 2, hidden: true));
        }), Options());

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True);
            Assert.That(preflight.Warnings.Select(warning => warning.Code), Is.EqualTo(new[] { VisionPreflightWords.INDEX_SHARED }), "a hidden object shares nothing");
            Assert.That(preflight.Inventory.Single(entry => entry.PassIndex == 2).Hidden, Is.EqualTo(1));
        });
    }

    [Test]
    public void ARunTheServerHasNoRoomForIsRefusedWithFramesTest()
    {
        var reading = VisionManifestReader.Read(VisionManifestWriter.Write(VisionGoldenFrames.Manifest()));
        var bound = VisionOptionsRules.StorageUpperBound(VisionOptionsRules.Resolve(Options()));

        Assert.Multiple(() =>
        {
            Assert.That(bound, Is.EqualTo(Math.Ceiling(Evaluate(Inventory(), Options()).BytesUpperBound * 1.5)), "one of two chunks is rendered twice");
            Assert.That(VisionPreflightRules.Evaluate(Inventory(), reading, Options(), bound).Runnable, Is.True, "it fits to the byte");
            Assert.That(VisionPreflightRules.Evaluate(Inventory(), reading, Options(), bound - 1).Refusals.Select(refusal => refusal.Code), Is.EqualTo(new[] { VisionPreflightWords.FRAMES }));
            Assert.That(VisionPreflightRules.Evaluate(Inventory(), reading, Options(), 0).Runnable, Is.True, "a server that says nothing refuses nothing");
        });
    }

    [Test]
    public void MoreFramesOfObjectsThanAHostKeepsAreRefusedWithFramesTest()
    {
        // The manifest maps three of them; what is asked here is the size alone.
        var crowded = Inventory(inventory => inventory.Objects = [.. Enumerable.Range(1, 1400).Select(pass => Object($"Grain.{pass}", pass))]);

        Assert.Multiple(() =>
        {
            Assert.That(Words(crowded, Options(options => options.LastFrame = 100_000)), Does.Not.Contain(VisionPreflightWords.FRAMES), "140 million");
            Assert.That(Words(Inventory(inventory => inventory.Objects = [.. crowded.Objects, Object("One more", 1401)]), Options(options => options.LastFrame = 100_000)), Does.Contain(VisionPreflightWords.FRAMES));
        });
    }

    [Test]
    public void ACategoryNoInstanceNamesIsUnusedTest()
    {
        var manifest = VisionGoldenFrames.Manifest();
        manifest.Categories.Add(new VisionCategoryData { Id = 9, Name = "cup" });

        var preflight = VisionPreflightRules.Evaluate(Inventory(), VisionManifestReader.Read(VisionManifestWriter.Write(manifest)), Options());

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Refusals.Select(refusal => refusal.Code), Is.EqualTo(new[] { VisionPreflightWords.CATEGORY_UNUSED }));
            Assert.That(preflight.CategoriesUnused, Is.EqualTo(new[] { 9 }));
        });
    }

    #endregion

    #region Scene Tests

    [Test]
    public void AnInventoryWithoutTheScenesSettingsKeepsTheCeilingTest()
    {
        // A Render before the scene's settings: the resolution and the samples stay the scene's, unknown.
        var preflight = Evaluate(Inventory(), Options(options => { options.ResolutionX = 0; options.ResolutionY = 0; }));
        var ceiling = VisionOptionsRules.BytesUpperBound(Options(options => { options.ResolutionX = 1024; options.ResolutionY = 1024; options.BatchSize = 32; }));

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True);
            Assert.That((preflight.Options.ResolutionX, preflight.Options.ResolutionY, preflight.Options.Samples), Is.EqualTo((0, 0, 0)));
            Assert.That(preflight.BytesUpperBound, Is.EqualTo(ceiling), "the 1,048,576-pixel ceiling");
            Assert.That(preflight.Warnings, Is.Empty, "no range to leave");
        });
    }

    [Test]
    public void TheScenesResolutionAndSamplesResolveWhatTheOptionsLeaveTest()
    {
        var preflight = Evaluate(SceneInventory(), Options(options => { options.ResolutionX = 0; options.ResolutionY = 0; }));
        var bound = VisionOptionsRules.BytesUpperBound(Options(options => { options.ResolutionX = 960; options.ResolutionY = 540; options.Samples = 128; options.BatchSize = 32; }));

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True, string.Join("; ", preflight.Refusals.Select(refusal => refusal.Detail)));
            Assert.That((preflight.Options.ResolutionX, preflight.Options.ResolutionY), Is.EqualTo((960, 540)), "1920x1080 at 50 %");
            Assert.That(preflight.Options.Samples, Is.EqualTo(128));
            Assert.That(preflight.BytesUpperBound, Is.EqualTo(bound), "the bound of the resolution the scene renders");
            Assert.That(preflight.BytesUpperBound, Is.LessThan(VisionOptionsRules.BytesUpperBound(Options(options => { options.ResolutionX = 1024; options.ResolutionY = 1024; options.BatchSize = 32; }))));
        });
    }

    [Test]
    public void TheScenesResolutionIsBlendersFloorTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionPreflightRules.SceneResolution(SceneInventory(scene => { scene.ResolutionX = 1001; scene.ResolutionY = 333; scene.ResolutionPercentage = 33; })), Is.EqualTo((330, 109)));
            Assert.That(VisionPreflightRules.SceneResolution(SceneInventory(scene => scene.ResolutionPercentage = null)), Is.Null);
            Assert.That(VisionPreflightRules.SceneResolution(Inventory()), Is.Null);
        });
    }

    [Test]
    public void OptionsThatSetTheResolutionAndSamplesKeepThemTest()
    {
        var preflight = Evaluate(SceneInventory(), Options(options => options.Samples = 8));

        Assert.Multiple(() =>
        {
            Assert.That((preflight.Options.ResolutionX, preflight.Options.ResolutionY, preflight.Options.Samples), Is.EqualTo((16, 12, 8)));
            Assert.That(preflight.BytesUpperBound, Is.EqualTo(Evaluate(Inventory(), Options(options => options.Samples = 8)).BytesUpperBound));
        });
    }

    [Test]
    public void TheScenesSettingsOutOfRangeAreRefusedTest()
    {
        var unset = Options(options => { options.ResolutionX = 0; options.ResolutionY = 0; });

        Assert.Multiple(() =>
        {
            Assert.That(Words(SceneInventory(scene => { scene.ResolutionX = 2048; scene.ResolutionY = 1024; scene.ResolutionPercentage = 100; }), unset),
                Is.EqualTo(new[] { VisionPreflightWords.RESOLUTION }), "over 1,048,576 pixels");
            Assert.That(Words(SceneInventory(scene => { scene.ResolutionX = 2048; scene.ResolutionY = 1024; scene.ResolutionPercentage = 50; }), unset), Is.Empty);
            Assert.That(Words(SceneInventory(scene => { scene.ResolutionX = 4; scene.ResolutionY = 4; scene.ResolutionPercentage = 1; }), unset),
                Is.EqualTo(new[] { VisionPreflightWords.RESOLUTION }), "no pixel");
            Assert.That(Words(SceneInventory(scene => scene.CyclesSamples = 8192), unset), Is.EqualTo(new[] { VisionPreflightWords.SAMPLES }));
            Assert.That(Words(SceneInventory(scene => scene.CyclesSamples = 8192), Options(options => options.Samples = 64)), Is.Empty, "the options' own samples");
            Assert.That(Words(SceneInventory(scene => { scene.ResolutionX = 8000; scene.ResolutionY = 8000; }), Options()), Is.Empty, "the options' own resolution");
        });
    }

    [Test]
    public void AFrameRangeThatLeavesTheScenesIsAWarningTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Warnings(SceneInventory(scene => scene.FrameEnd = 48), Options()), Is.EqualTo(new[] { VisionPreflightWords.FRAMES_OUTSIDE_SCENE }), "frames 49 to 64 are past it");
            Assert.That(Warnings(SceneInventory(scene => scene.FrameStart = 10), Options()), Is.EqualTo(new[] { VisionPreflightWords.FRAMES_OUTSIDE_SCENE }), "frames 1 to 9 are before it");
            Assert.That(Warnings(SceneInventory(scene => { scene.FrameStart = 1; scene.FrameEnd = 64; }), Options()), Is.Empty, "within it, its ends included");
            Assert.That(Warnings(SceneInventory(scene => scene.FrameEnd = null), Options()), Is.Empty, "an inventory that does not say the range");
            Assert.That(Evaluate(SceneInventory(scene => scene.FrameEnd = 48), Options()).Runnable, Is.True, "a warning, not a refusal");
        });
    }

    [Test]
    public void TheFrameRangeWarningNamesTheRangesByNumbersTest()
    {
        var preflight = Evaluate(SceneInventory(scene => { scene.FrameStart = 5; scene.FrameEnd = 48; }), Options());

        Assert.That(preflight.Warnings.Single().Detail, Is.EqualTo("frames 1 to 64 leave the scene's range 5 to 48: a rig may not hold past the range it was built for"));
    }

    #endregion

    #region Tools

    /// <summary>
    /// A template's inventory as a Render from 1.24.0 on reports it: <see cref="Inventory"/> with the scene's settings, frames
    /// 1 to 250 at step 1, 1920x1080 at 50 %, 128 Cycles samples.
    /// </summary>
    public static RenderValidateBlendData SceneInventory(Action<RenderValidateBlendData>? change = null)
    {
        return Inventory(inventory =>
        {
            inventory.FrameStart = 1;
            inventory.FrameEnd = 250;
            inventory.FrameStep = 1;
            inventory.ResolutionX = 1920;
            inventory.ResolutionY = 1080;
            inventory.ResolutionPercentage = 50;
            inventory.CyclesSamples = 128;
            change?.Invoke(inventory);
        });
    }

    /// <summary>A template's inventory as Render.ValidateBlend reports it: three labelled objects and a plane.</summary>
    public static RenderValidateBlendData Inventory(Action<RenderValidateBlendData>? change = null)
    {
        var inventory = new RenderValidateBlendData
        {
            IsValid = true,
            SceneEngine = VisionPreflightRules.CYCLES,
            RenderedViewLayers = ["ViewLayer"],
            Objects = [Object("Mug.001", 1), Object("Mug.002x", 2), Object("Bowl", 3), Object("Plane", 0), Object("Camera", 0)]
        };
        change?.Invoke(inventory);
        return inventory;
    }

    /// <summary>The options of a 64-frame run at 16x12.</summary>
    public static VisionOptionsData Options(Action<VisionOptionsData>? change = null)
    {
        var options = new VisionOptionsData { FirstFrame = 1, LastFrame = 64, ResolutionX = 16, ResolutionY = 12 };
        change?.Invoke(options);
        return options;
    }

    private static RenderObjectPassIndexData Object(string name, int passIndex, bool hidden = false)
    {
        return new RenderObjectPassIndexData { Name = name, Type = "MESH", PassIndex = passIndex, HideRender = hidden };
    }

    private static VisionPreflightData Evaluate(RenderValidateBlendData inventory, VisionOptionsData? options)
    {
        return VisionPreflightRules.Evaluate(inventory, VisionManifestReader.Read(VisionManifestWriter.Write(VisionGoldenFrames.Manifest())), options);
    }

    private static List<string> Words(RenderValidateBlendData inventory, VisionOptionsData? options = null)
    {
        return [.. Evaluate(inventory, options ?? Options()).Refusals.Select(refusal => refusal.Code)];
    }

    private static List<string> Warnings(RenderValidateBlendData inventory, VisionOptionsData options)
    {
        return [.. Evaluate(inventory, options).Warnings.Select(warning => warning.Code)];
    }

    #endregion
}
