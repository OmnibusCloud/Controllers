using Microsoft.Extensions.DependencyInjection;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Tests.Utils;
using OutWit.Controller.Render.Variables;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// What a server keeps of a job that runs <c>Render.FrameBatch.Annotated</c>: every variable the activity's
/// adapter sets is written with MemoryPack by the type its value has at run time, after the engine's own
/// registration, and read back the same (<see cref="RenderJobSnapshot"/>), else the job stays Processing for
/// good. The activity runs here through the engine host and a node, without Blender: its scene is not in the
/// blob store, so it ends with the fault download_failed and a result all the same.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class RenderAnnotatedServerKeepsTests
{
    #region Fields

    private string m_storageDir = null!;

    private RenderTestBlobService m_blobService = null!;

    private IWitEngine m_engine = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        var controllersPath = RenderTestAssetPaths.FindControllersPath()
                              ?? throw new DirectoryNotFoundException("@Controllers directory not found");

        m_storageDir = Path.Combine(Path.GetTempPath(), $"witcloud_annotated_keeps_{Guid.NewGuid():N}");
        m_blobService = new RenderTestBlobService(m_storageDir);

        WitEngineNodeSdk.Instance.Reload(
            useIsolatedContext: false,
            moduleFolder: controllersPath,
            configureServices: services => services.AddSingleton<IWitBlobService>(m_blobService));

        m_engine = WitEngineSdk.Instance;
        m_engine.Reload(
            useIsolatedContext: false,
            logger: null,
            moduleFolder: controllersPath,
            configureServices: services =>
            {
                services.AddSingleton<IWitBlobService>(m_blobService);
                services.AddSingleton<IWitNodesManager>(new RenderTestNodesManager(WitEngineNodeSdk.Instance));
            });
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_storageDir))
            Directory.Delete(m_storageDir, recursive: true);
    }

    #endregion

    #region Engine Tests

    [Test]
    public async Task TheActivitysResultIsKeptByAServerTest()
    {
        const string script = """
                              Job:Annotated(RenderTaskBatch:task)
                              {
                                  RenderAnnotatedBatch:result = Render.FrameBatch.Annotated(task);
                              }
                              """;

        var job = m_engine.Compile(script);
        var batch = new RenderTaskBatchData
        {
            SceneBlobId = Guid.NewGuid(),
            Options = new RenderOptionsData { ResolutionX = 64, ResolutionY = 64, Samples = 1 },
            Tasks = [new RenderTaskData { Frame = 1, TaskIndex = 0 }, new RenderTaskData { Frame = 2, TaskIndex = 1 }]
        };

        var status = await m_engine.ScheduleAndWaitAsync(job, batch);
        var result = job.Variables["result"].Value as RenderAnnotatedBatchData;

        Assert.Multiple(() =>
        {
            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
            Assert.That(result, Is.Not.Null);
            Assert.That(result!.Fault, Is.EqualTo(RenderAnnotatedFault.DOWNLOAD_FAILED));
            Assert.That(result.FirstFrame, Is.EqualTo(1));
            Assert.That(result.LastFrame, Is.EqualTo(2));
        });
        RenderJobSnapshot.AssertKept(job.Variables);
    }

    [Test]
    public void TheActivityAndItsVariablesAreRegisteredTest()
    {
        const string script = """
                              Job:Annotated(RenderTaskBatchCollection:tasks)
                              {
                                  RenderAnnotatedBatchCollection:rendered = Grid.ForEach(task in tasks) => Render.FrameBatch.Annotated(task);
                              }
                              """;

        var job = m_engine.Compile(script);

        Assert.That(job.Activities, Has.Count.EqualTo(1));
    }

    #endregion

    #region Value Tests

    [Test]
    public void TheValuesTheVariablesHoldAreKeptTest()
    {
        var completed = new RenderAnnotatedBatchData
        {
            SceneBlobId = Guid.NewGuid(), FirstFrame = 1, LastFrame = 32, ImagesBlobId = Guid.NewGuid(), ImagesSha256 = new string('a', 64),
            AnnotationsBlobId = Guid.NewGuid(), AnnotationsSha256 = new string('b', 64), LabelDigest = new string('c', 64), Frames = 32,
            BlenderVersion = "Blender 5.1.0", ReaderVersion = "TinyEXR.NET 1.3.0"
        };
        var faulted = new RenderAnnotatedBatchData { FirstFrame = 33, LastFrame = 64, Fault = RenderAnnotatedFault.INDEX_MISSING, ReaderVersion = "TinyEXR.NET 1.3.0" };

        var variables = new IWitVariable[]
        {
            new WitVariableRenderAnnotatedBatch("result", completed),
            new WitVariableRenderAnnotatedBatch("none", null),
            new WitVariableRenderAnnotatedBatchCollection("rendered", new List<RenderAnnotatedBatchData?> { completed, faulted, null }),
            new WitVariableRenderAnnotatedBatchCollection("forgotten", new List<RenderAnnotatedBatchData?>()),
            new WitVariableRenderAnnotatedBatchCollection("cloned", new List<RenderAnnotatedBatchData?> { completed }).Clone()
        };

        RenderJobSnapshot.AssertKept(variables);
    }

    [Test]
    public void ACollectionOfAnotherShapeWouldNotBeKeptTest()
    {
        // What the rule guards against: a value whose run-time type is an iterator.
        var iterator = new[] { new RenderAnnotatedBatchData() }.Select(item => item);

        Assert.That(RenderJobSnapshot.Unkept(iterator), Is.Not.Null);
    }

    #endregion
}
