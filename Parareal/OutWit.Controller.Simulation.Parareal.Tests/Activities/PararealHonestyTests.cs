using Microsoft.Extensions.DependencyInjection;
using OutWit.Controller.Simulation.Parareal.Tests.Mock;
using OutWit.Controller.Simulation.Parareal.Tests.Utils;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;
using OutWit.Math.Simulation.Model.Parareal;
using OutWit.Math.Simulation.Model.Problem;
using OutWit.Math.Simulation.Parareal;

namespace OutWit.Controller.Simulation.Parareal.Tests.Activities;

/// <summary>
/// A job never hands out a wrong timeline as a right one, and the server does for it only what it
/// has to: numbers that are none are refused where they appear, a timeline that did not converge says
/// so, the coarse problem is factorized once, and refused when it would be a fine one.
/// </summary>
[TestFixture]
public sealed class PararealHonestyTests
{
    #region Fields

    private readonly TestLog m_log = new();

    private string m_folder = null!;

    private SimulationTestBlobService m_blobs = null!;

    private FaultyAnswersNodesManager m_nodes = null!;

    #endregion

    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"witcloud_parareal_honest_{Guid.NewGuid():N}");
        m_blobs = new SimulationTestBlobService(m_folder);

        WitEngineNodeSdk.Instance.Reload(
            useIsolatedContext: false,
            moduleFolder: SimulationTestPaths.ControllersPath(),
            configureServices: services => services.AddSingleton<IWitBlobService>(m_blobs));

        m_nodes = new FaultyAnswersNodesManager(WitEngineNodeSdk.Instance);

        WitEngineSdk.Instance.Reload(
            useIsolatedContext: false,
            logger: m_log,
            moduleFolder: SimulationTestPaths.ControllersPath(),
            configureServices: services =>
            {
                services.AddSingleton<IWitBlobService>(m_blobs);
                services.AddSingleton<IWitNodesManager>(m_nodes);
            });
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    [SetUp]
    public void Setup()
    {
        m_nodes.Change = null;
        m_log.Clear();
    }

    #endregion

    #region Value Tests

    [Test]
    public void ANaNInTheModelIsRefusedByNameTest()
    {
        // It used to be "converged" after one iteration, with a timeline of NaN.
        var model = Plate(17);
        model.InitialPerNode![144] = double.NaN;

        var run = Solve(model, Options());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("initial temperature at node 144 is not a finite number"));
    }

    [Test]
    public void AFieldThatIsNoNumberNamesItsSlabTest()
    {
        m_nodes.Change = answer =>
        {
            if (answer.SlabIndex != 0)
                return;

            var state = PararealStateSnapshot.FromBlobBytes(File.ReadAllBytes(m_blobs.GetStoredPath(answer.StateOutBlobId)));
            state.Values[100] = double.NaN;
            answer.StateOutBlobId = m_blobs.UploadBytesAsync(state.ToBlobBytes(), "state.owsm").Result;
        };

        var run = Solve(Plate(17), Options());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("the field slab 0 came back with in iteration 1 is not finite (value 100 of 289 is NaN)"));
    }

    #endregion

    #region Convergence Tests

    [Test]
    public void ATimelineThatDidNotConvergeSaysSoTest()
    {
        var run = Solve(Plate(17), Options(iterations: 2, eps: 1e-14));

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), "the timeline may still be of use");
        Assert.That(Timeline(run).Convergence!.Converged, Is.False);
        Assert.That(run.Messages, Has.One.StartsWith("Warning: NOT converged after 2 iterations: correction "));
        Assert.That(m_log.Warnings, Has.One.Contains("NOT converged after 2 iterations"));
    }

    [Test]
    public void AsManyIterationsAsSlabsEndWithTheSolutionTest()
    {
        // The last correction is large, the states are the serial solution to the last bit.
        var model = Plate(17);
        var options = Options(iterations: 4, eps: 1e-14);

        var run = Solve(model, options);
        var timeline = Timeline(run);

        Assert.That(timeline.Convergence!.Converged, Is.True);
        Assert.That(timeline.Convergence.History[^1], Is.GreaterThan(1e-6));
        Assert.That(run.Messages, Is.Empty);

        var serial = PararealInMemorySolver.SolveSerialFine(model, options);
        for (var slab = 0; slab < 4; slab++)
            Fields.AreTheSame(timeline.Fields[slab], serial[slab + 1], $"the end of slab {slab}");
    }

    #endregion

    #region Server Tests

    [Test]
    public void TheCoarseProblemIsFactorizedOnceTest()
    {
        // Slice makes the kernel. When Init names the same one it never reads the model again, so it
        // does not notice that the file is gone bad; naming another one it would have to.
        var blob = m_blobs.UploadBytesAsync(Plate(17).ToBlobBytes(), "model.owsm").Result;
        var options = Options();

        var slice = JobRun.Of("Job:Slice(Blob:model, PararealOptions:opts) { PararealPlan:plan = Parareal.Slice(model, opts); }").Start(blob, options).Finish();
        Assert.That(slice.Result, Is.EqualTo(WitProcessingResult.Completed), slice.Status.Message);
        Assert.That(((PararealPlanData)slice["plan"]!).Coarsening, Is.EqualTo(2), "the options ask for 0: whatever is right");

        File.WriteAllText(m_blobs.GetStoredPath(blob), "no model");

        var init = JobRun.Of("Job:Init(Blob:model, PararealPlan:plan) { PararealState:state = Parareal.Init(model, plan); }").Start(blob, slice["plan"]!).Finish();
        Assert.That(init.Result, Is.EqualTo(WitProcessingResult.Completed), init.Status.Message);
    }

    [Test]
    public void ACoarseProblemAsLargeAsAFineOneIsRefusedTest()
    {
        // 83 cells a side have no factor of 2, 3 or 4: G would run on 600 000 nodes, on the server.
        var model = new SimulationModelDefinition { Nx = 84, Ny = 84, Nz = 84, Hx = 0.01, Hy = 0.01, Hz = 0.01, SourceConstant = 1 };
        foreach (var face in Enum.GetValues<SimulationFace>())
            model.Boundaries.Add(new SimulationBoundaryCondition(face, SimulationBcKind.Neumann, 0));

        var run = Solve(model, Options());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("84 x 84 x 84 nodes, coarsening 1").And.Contain("GB on the server").And.Contain("Choose a grid"));
    }

    [Test]
    public void AGridTheServerWouldSufferFromIsNamedToTheUserTest()
    {
        // 19 cells a side: legal and small enough, and still the one shape that makes the run serial.
        var model = new SimulationModelDefinition { Nx = 20, Ny = 20, Nz = 20, Hx = 0.05, Hy = 0.05, Hz = 0.05, SourceConstant = 1 };
        foreach (var face in Enum.GetValues<SimulationFace>())
            model.Boundaries.Add(new SimulationBoundaryCondition(face, SimulationBcKind.Neumann, 0));

        var run = Solve(model, Options());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Assert.That(run.Messages, Has.One.StartsWith("Warning: The coarse propagator runs on the fine grid (8000 nodes)"));
    }

    #endregion

    #region Body Tests

    [Test]
    public void AThinWalledBodyIsSolvedTest()
    {
        // A round tube with a wall of two nodes, insulated, source 1, at 20 everywhere: after t = 1 at 21.
        // At every second node only loose nodes of the wall remain.
        var model = Plate(41);
        model.InitialPerNode = null;
        model.InitialConstant = 20;
        model.SourceConstant = 1;
        model.Boundaries.Clear();
        foreach (var face in new[] { SimulationFace.XMin, SimulationFace.XMax, SimulationFace.YMin, SimulationFace.YMax })
            model.Boundaries.Add(new SimulationBoundaryCondition(face, SimulationBcKind.Neumann, 0));

        for (var j = 0; j < 41; j++)
        for (var i = 0; i < 41; i++)
        {
            var radius = double.Sqrt((i - 20) * (i - 20) + (j - 20) * (j - 20));
            if (radius is < 17.5 or > 19.5)
                model.VoidNodes.Add(i + 41 * j);
        }

        var run = Solve(model, Options(time: 1));

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        var final = Timeline(run).Fields[^1];
        Assert.That(Enumerable.Range(0, model.NodeCount).Except(model.VoidNodes).Select(node => final[node]), Is.All.EqualTo(21).Within(1e-9));
    }

    #endregion

    #region Tools

    private static PararealOptionsData Options(int iterations = 10, double eps = 1e-6, double time = 0.5)
    {
        return new PararealOptionsData { Slabs = 4, FineStepsPerSlab = 5, TotalTime = time, MaxIterations = iterations, Eps = eps };
    }

    private JobRun Solve(SimulationModelDefinition model, PararealOptionsData options)
    {
        var blob = m_blobs.UploadBytesAsync(model.ToBlobBytes(), "model.owsm").Result;

        return JobRun.Of(SimulationTestPaths.ReadScript()).Start(blob, options).Finish();
    }

    private PararealTimeline Timeline(JobRun run)
    {
        return PararealTimeline.FromBlobBytes(File.ReadAllBytes(m_blobs.GetStoredPath((Guid)run["timeline"]!)));
    }

    private static SimulationModelDefinition Plate(int side)
    {
        var model = new SimulationModelDefinition { Nx = side, Ny = side, Hx = 1.0 / (side - 1), Hy = 1.0 / (side - 1) };
        model.InitialPerNode = Enumerable.Range(0, side * side).Select(node => (double)(node % side * (side - 1 - node % side))).ToArray();
        foreach (var face in new[] { SimulationFace.XMin, SimulationFace.XMax, SimulationFace.YMin, SimulationFace.YMax })
            model.Boundaries.Add(new SimulationBoundaryCondition(face, SimulationBcKind.Dirichlet, 0));

        return model;
    }

    #endregion
}
