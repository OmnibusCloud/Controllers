using System.Text.Json;
using OutWit.Common.MemoryPack;
using OutWit.Common.NUnit;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Tests.Variables;

[TestFixture]
public class RenderValidateBlendDataTests
{
    #region Is Tests

    [Test]
    public void IsEqualTest()
    {
        var data = new RenderValidateBlendData
        {
            IsValid = false,
            Issues = ["Particle simulation 'Cube' is not yet portable to remote rendering in the current v1 flow."],
            Warnings = ["Scene uses external font 'Arial'."]
        };

        Assert.That(data, Was.EqualTo(data.Clone()));
    }

    [Test]
    public void IsNotEqualDifferentValidityTest()
    {
        var valid = new RenderValidateBlendData { IsValid = true };
        var invalid = new RenderValidateBlendData { IsValid = false };
        Assert.That(valid, Was.Not.EqualTo(invalid));
    }

    [Test]
    public void IsNotEqualDifferentIssuesTest()
    {
        var d1 = new RenderValidateBlendData { IsValid = false, Issues = ["soft body simulation"] };
        var d2 = new RenderValidateBlendData { IsValid = false, Issues = ["rigid body simulation"] };
        Assert.That(d1, Was.Not.EqualTo(d2));
    }

    [Test]
    public void IsNotEqualDifferentWarningsTest()
    {
        var d1 = new RenderValidateBlendData { Warnings = ["one"] };
        var d2 = new RenderValidateBlendData { Warnings = ["one", "two"] };
        Assert.That(d1, Was.Not.EqualTo(d2));
    }

    [Test]
    public void IsNotEqualDifferentObjectsTest()
    {
        var d1 = WithInventory();
        var d2 = WithInventory();
        d2.Objects[1].PassIndex = 9;
        Assert.That(d1, Was.Not.EqualTo(d2));
    }

    [Test]
    public void IsNotEqualDifferentScriptedDriversTest()
    {
        var d1 = WithInventory();
        var d2 = WithInventory();
        d2.ScriptedDrivers.Clear();
        Assert.That(d1, Was.Not.EqualTo(d2));
    }

    [Test]
    public void IsNotEqualDifferentRenderedViewLayersTest()
    {
        var d1 = WithInventory();
        var d2 = WithInventory();
        d2.RenderedViewLayers.Add("Third");
        Assert.That(d1, Was.Not.EqualTo(d2));
    }

    [Test]
    public void IsNotEqualDifferentSceneEngineTest()
    {
        var d1 = WithInventory();
        var d2 = WithInventory();
        d2.SceneEngine = "BLENDER_EEVEE";
        Assert.That(d1, Was.Not.EqualTo(d2));

        d2.SceneEngine = null;
        Assert.That(d1, Was.Not.EqualTo(d2));
    }

    [Test]
    public void IsNotEqualDifferentSceneSettingsTest()
    {
        var changes = new Action<RenderValidateBlendData>[]
        {
            me => me.FrameStart = 2,
            me => me.FrameEnd = null,
            me => me.FrameStep = 3,
            me => me.ResolutionX = 641,
            me => me.ResolutionY = 481,
            me => me.ResolutionPercentage = 50,
            me => me.CyclesSamples = null
        };

        Assert.Multiple(() =>
        {
            foreach (var change in changes)
            {
                var changed = WithInventory();
                change(changed);
                Assert.That(changed, Was.Not.EqualTo(WithInventory()));
            }
        });
    }

    #endregion

    #region Clone Tests

    [Test]
    public void ClonePreservesAllFieldsTest()
    {
        var data = new RenderValidateBlendData
        {
            IsValid = false,
            Issues = ["issue-1", "issue-2"],
            Warnings = ["warning-1"]
        };

        var clone = (RenderValidateBlendData)data.Clone();

        Assert.That(clone.IsValid, Is.False);
        Assert.That(clone.Issues, Is.EqualTo(new[] { "issue-1", "issue-2" }));
        Assert.That(clone.Warnings, Is.EqualTo(new[] { "warning-1" }));
    }

    [Test]
    public void CloneProducesIndependentListsTest()
    {
        var data = new RenderValidateBlendData { Issues = ["issue-1"], Warnings = ["warning-1"] };
        var clone = (RenderValidateBlendData)data.Clone();

        clone.Issues.Add("issue-2");
        clone.Warnings.Add("warning-2");

        Assert.That(data.Issues, Has.Count.EqualTo(1));
        Assert.That(data.Warnings, Has.Count.EqualTo(1));
    }

    [Test]
    public void CloneCopiesTheInventoryDeeplyTest()
    {
        var data = WithInventory();
        var clone = (RenderValidateBlendData)data.Clone();

        Assert.That(clone, Was.EqualTo(data));

        clone.Objects[0].Name = "Renamed";
        clone.ScriptedDrivers.Add("objects[\"Other\"].location[0]");
        clone.RenderedViewLayers.Clear();

        Assert.That(data.Objects[0].Name, Is.EqualTo("Cube"));
        Assert.That(data.ScriptedDrivers, Has.Count.EqualTo(1));
        Assert.That(data.RenderedViewLayers, Has.Count.EqualTo(2));
    }

    #endregion

    #region MemoryPack Tests

    [Test]
    public void MemoryPackRoundtripTest()
    {
        var data = new RenderValidateBlendData
        {
            IsValid = false,
            Issues = ["Rigid body simulation 'Cube' is not yet portable to remote rendering in the current v1 flow."],
            Warnings = ["Scene uses external volume 'Smoke'."]
        };

        var clone = data.MemoryPackClone();
        Assert.That(clone, Was.EqualTo(data));
    }

    [Test]
    public void MemoryPackRoundtripWithInventoryTest()
    {
        var data = WithInventory();

        var clone = data.MemoryPackClone();

        Assert.That(clone, Was.EqualTo(data));
        Assert.That(clone.Objects, Has.Count.EqualTo(3));
        Assert.That(clone.SceneEngine, Is.EqualTo("CYCLES"));
        Assert.That((clone.FrameStart, clone.FrameEnd, clone.FrameStep), Is.EqualTo(((int?)1, (int?)120, (int?)1)));
        Assert.That((clone.ResolutionX, clone.ResolutionY, clone.ResolutionPercentage, clone.CyclesSamples), Is.EqualTo(((int?)640, (int?)480, (int?)100, (int?)64)));
    }

    [Test]
    public void MemoryPackRoundtripKeepsUnknownSettingsNullTest()
    {
        var data = WithInventory();
        data.CyclesSamples = null;
        data.FrameStep = null;

        var clone = data.MemoryPackClone();

        Assert.That(clone, Was.EqualTo(data));
        Assert.That(clone.CyclesSamples, Is.Null);
        Assert.That(clone.FrameStep, Is.Null);
    }

    #endregion

    #region Json Tests

    [Test]
    public void AdapterJsonCarriesTheInventoryFieldsTest()
    {
        // Render.ValidateBlend returns JsonSerializer.Serialize(validation) with the default options.
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(WithInventory()));
        var root = document.RootElement;

        Assert.That(root.GetProperty("IsValid").GetBoolean(), Is.True);
        Assert.That(root.GetProperty("Issues").GetArrayLength(), Is.EqualTo(0));
        Assert.That(root.GetProperty("Warnings").GetArrayLength(), Is.EqualTo(0));

        var objects = root.GetProperty("Objects").EnumerateArray().ToList();
        Assert.That(objects, Has.Count.EqualTo(3));
        Assert.That(objects[1].GetProperty("Name").GetString(), Is.EqualTo("Sphere"));
        Assert.That(objects[1].GetProperty("Type").GetString(), Is.EqualTo("MESH"));
        Assert.That(objects[1].GetProperty("PassIndex").GetInt32(), Is.EqualTo(2));
        Assert.That(objects[2].GetProperty("HideRender").GetBoolean(), Is.True);

        Assert.That(root.GetProperty("ScriptedDrivers")[0].GetString(), Is.EqualTo("objects[\"Sphere\"].location[2]"));
        Assert.That(root.GetProperty("RenderedViewLayers").EnumerateArray().Select(me => me.GetString()), Is.EqualTo(new[] { "ViewLayer", "Second" }));
        Assert.That(root.GetProperty("SceneEngine").GetString(), Is.EqualTo("CYCLES"));
        Assert.That(root.GetProperty("FrameStart").GetInt32(), Is.EqualTo(1));
        Assert.That(root.GetProperty("FrameEnd").GetInt32(), Is.EqualTo(120));
        Assert.That(root.GetProperty("FrameStep").GetInt32(), Is.EqualTo(1));
        Assert.That(root.GetProperty("ResolutionX").GetInt32(), Is.EqualTo(640));
        Assert.That(root.GetProperty("ResolutionY").GetInt32(), Is.EqualTo(480));
        Assert.That(root.GetProperty("ResolutionPercentage").GetInt32(), Is.EqualTo(100));
        Assert.That(root.GetProperty("CyclesSamples").GetInt32(), Is.EqualTo(64));
    }

    [Test]
    public void AdapterJsonWritesAnUnknownSettingAsNullTest()
    {
        var data = WithInventory();
        data.CyclesSamples = null;

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(data));

        Assert.That(document.RootElement.GetProperty("CyclesSamples").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public void AdapterJsonReadsBackTest()
    {
        var data = WithInventory();

        var read = JsonSerializer.Deserialize<RenderValidateBlendData>(JsonSerializer.Serialize(data));

        Assert.That(read, Was.EqualTo(data));
    }

    [Test]
    public void OldJsonReadsIntoEmptyInventoryTest()
    {
        var data = JsonSerializer.Deserialize<RenderValidateBlendData>("{\"IsValid\":true,\"Issues\":[],\"Warnings\":[\"w\"]}");

        Assert.That(data, Is.Not.Null);
        Assert.That(data!.Warnings, Is.EqualTo(new[] { "w" }));
        Assert.That(data.Objects, Is.Empty);
        Assert.That(data.ScriptedDrivers, Is.Empty);
        Assert.That(data.RenderedViewLayers, Is.Empty);
        Assert.That(data.SceneEngine, Is.Null);
        Assert.That(new[] { data.FrameStart, data.FrameEnd, data.FrameStep, data.ResolutionX, data.ResolutionY, data.ResolutionPercentage, data.CyclesSamples },
            Has.All.Null, "the JSON of a Render before 1.24.0 says nothing of the scene's settings");
    }

    #endregion

    #region Tools

    private static RenderValidateBlendData WithInventory()
    {
        return new RenderValidateBlendData
        {
            IsValid = true,
            Objects =
            [
                new RenderObjectPassIndexData { Name = "Cube", Type = "MESH", PassIndex = 1 },
                new RenderObjectPassIndexData { Name = "Sphere", Type = "MESH", PassIndex = 2 },
                new RenderObjectPassIndexData { Name = "Hidden", Type = "MESH", PassIndex = 3, HideRender = true }
            ],
            ScriptedDrivers = ["objects[\"Sphere\"].location[2]"],
            RenderedViewLayers = ["ViewLayer", "Second"],
            SceneEngine = "CYCLES",
            FrameStart = 1,
            FrameEnd = 120,
            FrameStep = 1,
            ResolutionX = 640,
            ResolutionY = 480,
            ResolutionPercentage = 100,
            CyclesSamples = 64
        };
    }

    #endregion
}
