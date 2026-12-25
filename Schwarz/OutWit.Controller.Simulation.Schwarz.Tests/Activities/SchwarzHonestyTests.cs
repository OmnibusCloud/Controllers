using Microsoft.Extensions.DependencyInjection;
using OutWit.Controller.Simulation.Schwarz.Tests.Mock;
using OutWit.Controller.Simulation.Schwarz.Tests.Utils;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;
using OutWit.Math.Simulation.Model.Schwarz;
using OutWit.Math.Simulation.Model.Problem;
using OutWit.Math.Simulation.Model.Results;
using OutWit.Math.Simulation.Numerics;

namespace OutWit.Controller.Simulation.Schwarz.Tests.Activities;

/// <summary>
/// A job never hands out a wrong field as a right one: numbers that are none are refused where they
/// appear, a budget that means nothing is refused at the start, and a field that did not converge
/// says so to whoever started the job.
/// </summary>
[TestFixture]
public sealed class SchwarzHonestyTests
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
        m_folder = Path.Combine(Path.GetTempPath(), $"witcloud_schwarz_honest_{Guid.NewGuid():N}");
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

    [TestCase(1)]
    [TestCase(4)]
    public void ANaNInTheModelIsRefusedByNameTest(int parts)
    {
        // One part used to be the silent case: a residual of zero, "converged", and a field of NaN.
        var model = Plate(17);
        model.SourcePerNode = new double[model.NodeCount];
        model.SourcePerNode[144] = double.NaN;

        var run = Solve(model, new SchwarzOptionsData { Parts = parts });

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("heat source at node 144 is not a finite number"));
    }

    [Test]
    public void AResidualThatIsNoNumberNamesItsSubdomainTest()
    {
        m_nodes.Change = answer =>
        {
            if (answer.SubdomainIndex == 2 && answer.Round == 3)
                answer.ResidualSquared = double.NaN;
        };

        var run = Solve(Plate(25), new SchwarzOptionsData());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("subdomain 2 reported a residual that is no norm").And.Contain("in round 3"));
    }

    [Test]
    public void AFieldThatIsNoNumberNamesItsSubdomainTest()
    {
        m_nodes.Change = answer =>
        {
            if (answer.SubdomainIndex != 1 || answer.FieldBlobId is not { } blob)
                return;

            var slice = SimulationFieldSlice.FromBlobBytes(File.ReadAllBytes(m_blobs.GetStoredPath(blob)));
            slice.Values[7] = double.NaN;
            answer.FieldBlobId = m_blobs.UploadBytesAsync(slice.ToBlobBytes(), "field.owsm").Result;
        };

        var run = Solve(Plate(25), new SchwarzOptionsData());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("the field of subdomain 1 is not finite (value 7 of"));
    }

    #endregion

    #region Option Tests

    [TestCase(0)]
    [TestCase(-1)]
    public void ABudgetWithoutRoundsIsRefusedBeforeAnyWorkTest(int rounds)
    {
        var blobs = Directory.GetFiles(m_folder).Length;

        var run = Solve(Plate(25), new SchwarzOptionsData { MaxRounds = rounds });

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain($"MaxRounds = {rounds}"));
        Assert.That(Directory.GetFiles(m_folder), Has.Length.EqualTo(blobs + 1), "the model and nothing else");
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(double.NaN)]
    public void AToleranceThatMeansNothingIsRefusedTest(double eps)
    {
        var run = Solve(Plate(25), new SchwarzOptionsData { Eps = eps });

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(run.Status.Message, Does.Contain("Eps must be positive"));
    }

    [Test]
    public void TheDefaultOptionsSolveAnOrdinaryPlateTest()
    {
        var model = Plate(65);

        var run = Solve(model, new SchwarzOptionsData());

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        var field = Field(run);
        Assert.That(field.Convergence!.Converged, Is.True);
        Fields.AreClose(field.Values, SimulationReferenceSolver.Solve(model), 1e-7, "the field");
        Assert.That(run.Messages, Is.Empty, "nothing to warn about");
    }

    #endregion

    #region Convergence Tests

    [Test]
    public void AFieldThatDidNotConvergeSaysSoTest()
    {
        var run = Solve(Plate(25), new SchwarzOptionsData { MaxRounds = 3 });

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), "the field may still be of use");
        Assert.That(Field(run).Convergence!.Converged, Is.False);
        Assert.That(run.Messages, Has.One.StartsWith("Warning: NOT converged after 3 rounds: residual "));
        Assert.That(m_log.Warnings, Has.One.Contains("NOT converged after 3 rounds"));
    }

    #endregion

    #region Body Tests

    [Test]
    public void APartInEmptySpaceIsSolvedLikeTheOthersTest()
    {
        // An L in four parts: the fourth lies in empty space.
        var model = Plate(21);
        for (var j = 10; j < 21; j++)
        for (var i = 10; i < 21; i++)
            model.VoidNodes.Add(i + 21 * j);

        var run = Solve(model, new SchwarzOptionsData { Overlap = 2, Eps = 1e-11 });

        Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
        Fields.AreClose(Field(run).Values, SimulationReferenceSolver.Solve(model), 1e-9, "the field of the L");
    }

    #endregion

    #region Tools

    private JobRun Solve(SimulationModelDefinition model, SchwarzOptionsData options)
    {
        var blob = m_blobs.UploadBytesAsync(model.ToBlobBytes(), "model.owsm").Result;

        return JobRun.Of(SimulationTestPaths.ReadScript()).Start(blob, options).Finish();
    }

    private SimulationFieldSlice Field(JobRun run)
    {
        return SimulationFieldSlice.FromBlobBytes(File.ReadAllBytes(m_blobs.GetStoredPath((Guid)run["field"]!)));
    }

    private static SimulationModelDefinition Plate(int side)
    {
        var model = new SimulationModelDefinition { Nx = side, Ny = side, Hx = 1.0 / (side - 1), Hy = 1.0 / (side - 1), SourceConstant = 1 };
        foreach (var face in new[] { SimulationFace.XMin, SimulationFace.XMax, SimulationFace.YMin, SimulationFace.YMax })
            model.Boundaries.Add(new SimulationBoundaryCondition(face, SimulationBcKind.Dirichlet, 0));

        return model;
    }

    #endregion
}
