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

    #region Tools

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

    #endregion
}
