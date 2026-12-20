using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Activities;
using OutWit.Controller.Render.Adapters;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Variables;
using OutWit.Engine.Data.References;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Tests.Activities;

/// <summary>
/// The activities that split and collect fail when the variable they return into does not take the
/// value, as every other activity of the controller does. They used to say nothing: the script went
/// on with a collection that was empty, or held what an earlier call had put there.
/// </summary>
[TestFixture]
public sealed class RenderRefusedValueTests
{
    #region Constants

    private const string RESULT = "result";

    private static readonly string[] ACTIVITIES =
    [
        "Render.Collect", "Render.Split", "Render.SplitBatched", "Render.SplitTiles", "Render.SplitTilesBatched"
    ];

    #endregion

    #region Fields

    private RenderTestBlobService m_blobs = null!;

    private string m_storageDir = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        m_storageDir = Path.Combine(Path.GetTempPath(), $"witcloud_render_refused_test_{Guid.NewGuid():N}");
        m_blobs = new RenderTestBlobService(m_storageDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_storageDir))
            Directory.Delete(m_storageDir, recursive: true);
    }

    #endregion

    #region Tests

    [TestCaseSource(nameof(ACTIVITIES))]
    public async Task AValueTheVariableRefusesFailsTheActivityTest(string name)
    {
        var kept = new RenderOptionsData();
        var variable = new WitVariableRenderOptions(RESULT, kept);

        var status = await RunAsync(name, variable);

        Assert.Multiple(() =>
        {
            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(status.Message, Does.Contain($"Failed to set return value '{RESULT}' for {name}."));
            Assert.That(variable.GetValue(), Is.SameAs(kept), "the variable keeps what it has");
        });
    }

    [TestCaseSource(nameof(ACTIVITIES))]
    public async Task ACallThatIsAssignedToNothingFailsTest(string name)
    {
        // What it made would be lost; the other activities of the controller fail here as well.
        var status = await RunAsync(name, new WitVariableObject("other"));

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(status.Message, Does.Contain("Failed to set return value"));
    }

    [TestCaseSource(nameof(ACTIVITIES))]
    public async Task AValueTheVariableTakesIsSetAsBeforeTest(string name)
    {
        var variable = new WitVariableObject(RESULT);

        var status = await RunAsync(name, variable);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        Assert.That(variable.GetValue(), Is.InstanceOf<System.Collections.ICollection>().And.Not.Empty);
    }

    #endregion

    #region Tools

    private async Task<IWitProcessingStatus> RunAsync(string name, IWitVariable result)
    {
        var manager = new RenderIdleProcessingManager();
        var logger = NullLogger.Instance;

        (IWitProcessingAdapter Adapter, IWitActivity Activity) run = name switch
        {
            "Render.Collect" => (new WitActivityAdapterRenderCollect(manager, m_blobs, logger),
                new WitActivityRenderCollect { Results = (WitReference)"results", Options = (WitReference)"options" }),
            "Render.Split" => (new WitActivityAdapterRenderSplit(manager, logger),
                new WitActivityRenderSplit { Scene = (WitReference)"scene", StartFrame = (WitReference)"one", EndFrame = (WitReference)"two", Options = (WitReference)"options" }),
            "Render.SplitBatched" => (new WitActivityAdapterRenderSplitBatched(manager, m_blobs, logger),
                new WitActivityRenderSplitBatched { Scene = (WitReference)"scene", StartFrame = (WitReference)"one", EndFrame = (WitReference)"two", Options = (WitReference)"options" }),
            "Render.SplitTiles" => (new WitActivityAdapterRenderSplitTiles(manager, m_blobs, logger),
                new WitActivityRenderSplitTiles { Scene = (WitReference)"scene", Frame = (WitReference)"one", TilesX = (WitReference)"two", TilesY = (WitReference)"two", Options = (WitReference)"options", TileOptions = (WitReference)"tiles" }),
            "Render.SplitTilesBatched" => (new WitActivityAdapterRenderSplitTilesBatched(manager, m_blobs, logger),
                new WitActivityRenderSplitTilesBatched { Scene = (WitReference)"scene", Frame = (WitReference)"one", TilesX = (WitReference)"two", TilesY = (WitReference)"two", Options = (WitReference)"options", TileOptions = (WitReference)"tiles" }),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
        };

        ((IWitFunction)run.Activity).SetReturnReference(RESULT);

        var pool = new RenderHonestVariables(
            result,
            new WitVariableObject("scene", Guid.NewGuid()),
            new WitVariableObject("one", 1),
            new WitVariableObject("two", 2),
            new WitVariableObject("options", new RenderOptionsData { Format = RenderFormat.PNG, Engine = RenderEngine.Cycles, Samples = 16, ResolutionX = 64, ResolutionY = 64 }),
            new WitVariableObject("tiles", new TileOptionsData { OverlapPx = 0, BlendMode = TileBlendMode.CenterPriorityCrop }),
            new WitVariableRenderResultCollection("results", [new RenderResultData { Index = 1, ImageBlobId = Guid.NewGuid() }, new RenderResultData { Index = 2, ImageBlobId = Guid.NewGuid() }]));

        return await run.Adapter.Process(Guid.NewGuid(), Guid.NewGuid(), run.Activity, null, pool, false);
    }

    #endregion
}
