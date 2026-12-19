using OutWit.Controller.Simulation.Schwarz.Activities;
using OutWit.Controller.Testing;
using OutWit.Math.Simulation.Model.Schwarz;

namespace OutWit.Controller.Simulation.Schwarz.Tests.Wire;

/// <summary>
/// The names scripts use for the activities and variables of Schwarz, and the layout of everything
/// that travels: the options come from the application, tasks and results go between the server and the
/// nodes. The data types live in the packaged core, so this is also what notices a core that has moved them.
/// </summary>
[TestFixture]
public sealed class SchwarzWireLayoutTests
{
    #region Constants

    private static readonly string BASELINE = RepositoryFiles.PathOf("Schwarz", "OutWit.Controller.Simulation.Schwarz.Tests", "Wire", "wire-layout.baseline.json");

    private static readonly Guid FIRST = new("00112233-4455-6677-8899-aabbccddeeff");

    private static readonly Guid SECOND = new("ffeeddcc-bbaa-9988-7766-554433221100");

    #endregion

    #region Fields

    private readonly WireLayout m_layout = new(
        [typeof(WitActivitySchwarzSolveSubdomain).Assembly, typeof(SchwarzTaskData).Assembly],
        new Dictionary<Type, object>
        {
            [typeof(SchwarzOptionsData)] = new SchwarzOptionsData { Parts = 1, Overlap = 2, Eps = 0.5, MaxRounds = 3, Coarse = true, ThreadsPerNode = 4 },
            [typeof(SchwarzPlanData)] = new SchwarzPlanData
            {
                Parts = 1, Dof = 2, Overlap = 3, Eps = 0.5, SubdomainBlobIds = [FIRST, SECOND],
                Neighbors = [new SchwarzNeighborsData { SubdomainIndex = 4, Producers = [5, 6] }]
            },
            [typeof(SchwarzNeighborsData)] = new SchwarzNeighborsData { SubdomainIndex = 1, Producers = [2, 3] },
            [typeof(SchwarzRoundData)] = new SchwarzRoundData
            {
                Round = 1, Residual = 0.25, InitialResidual = 0.5, Eps = 0.125,
                Boundaries = [new SchwarzBoundarySetData { SubdomainIndex = 2, BlobIds = [FIRST] }],
                History = [0.5, 0.25]
            },
            [typeof(SchwarzBoundarySetData)] = new SchwarzBoundarySetData { SubdomainIndex = 1, BlobIds = [FIRST, SECOND] },
            [typeof(SchwarzTaskData)] = new SchwarzTaskData { SubdomainIndex = 1, SubdomainBlobId = FIRST, Dof = 2, Round = 3, BoundaryInBlobIds = [SECOND], EmitField = true },
            [typeof(SchwarzResultData)] = new SchwarzResultData
            {
                SubdomainIndex = 1, Round = 2, BoundaryOutBlobId = FIRST, ResidualSquared = 0.25, ResidualSum = -0.5, FieldBlobId = SECOND
            }
        },
        // The core's assembly holds the types of both simulation controllers.
        type => type.Assembly != typeof(SchwarzTaskData).Assembly || type.Namespace == typeof(SchwarzTaskData).Namespace);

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
