using OutWit.Controller.Simulation.Parareal.Activities;
using OutWit.Controller.Testing;
using OutWit.Math.Simulation.Model.Parareal;

namespace OutWit.Controller.Simulation.Parareal.Tests.Wire;

/// <summary>
/// The names scripts use for the activities and variables of Parareal, and the layout of everything
/// that travels: the options come from the application, tasks and results go between the server and the
/// nodes. The data types live in the packaged core, so this is also what notices a core that has moved them.
/// </summary>
[TestFixture]
public sealed class PararealWireLayoutTests
{
    #region Constants

    private static readonly string BASELINE = RepositoryFiles.PathOf("Parareal", "OutWit.Controller.Simulation.Parareal.Tests", "Wire", "wire-layout.baseline.json");

    private static readonly Guid FIRST = new("00112233-4455-6677-8899-aabbccddeeff");

    private static readonly Guid SECOND = new("ffeeddcc-bbaa-9988-7766-554433221100");

    #endregion

    #region Fields

    private readonly WireLayout m_layout = new(
        [typeof(WitActivityPararealPropagate).Assembly, typeof(PararealTaskData).Assembly],
        new Dictionary<Type, object>
        {
            [typeof(PararealOptionsData)] = new PararealOptionsData
            {
                Slabs = 1, Eps = 0.5, MaxIterations = 2, Coarsening = 3, SliceByBenchmark = true, TotalTime = 0.25, FineStepsPerSlab = 4, SnapshotsPerSlab = 5
            },
            [typeof(PararealPlanData)] = new PararealPlanData
            {
                Slabs = 1, Dof = 2, SlabBoundaries = [0, 0.25], ModelBlobId = FIRST, FineStepsPerSlab = 3, Coarsening = 4, Eps = 0.5, SnapshotsPerSlab = 5
            },
            [typeof(PararealStateData)] = new PararealStateData
            {
                Round = 1, CorrectionNorm = 0.25, Scale = 0.5, Eps = 0.125, StateBlobIds = [FIRST, SECOND], History = [0.5, 0.25]
            },
            [typeof(PararealTaskData)] = new PararealTaskData
            {
                SlabIndex = 1, ModelBlobId = FIRST, StateInBlobId = SECOND, SlabStart = 0.25, SlabEnd = 0.5, Steps = 2, Dof = 3,
                EmitSnapshots = true, SnapshotsPerSlab = 4, TimeStep = 0.125
            },
            [typeof(PararealResultData)] = new PararealResultData { SlabIndex = 1, StateOutBlobId = FIRST, SnapshotPackBlobId = SECOND }
        },
        // The core's assembly holds the types of both simulation controllers.
        type => type.Assembly != typeof(PararealTaskData).Assembly || type.Namespace == typeof(PararealTaskData).Namespace);

    #endregion

    #region Layout Tests

    [Test]
    public void TheNamesScriptsUseAreTheBaselinesTest()
    {
        WireLayoutChecks.NamesAreTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void EveryTypeThatTravelsHasTheBaselinesLayoutTest()
    {
        WireLayoutChecks.LayoutIsTheBaselines(m_layout, BASELINE);
    }

    [Test]
    public void TheBytesOfTheBaselineAreReadTest()
    {
        WireLayoutChecks.TheBaselinesBytesAreRead(m_layout, BASELINE);
    }

    #endregion
}
