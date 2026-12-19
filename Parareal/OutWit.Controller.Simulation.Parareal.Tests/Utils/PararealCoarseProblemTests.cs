using OutWit.Controller.Simulation.Parareal.Utils;
using OutWit.Math.Simulation.Model.Problem;

namespace OutWit.Controller.Simulation.Parareal.Tests.Utils;

/// <summary>
/// What a job may ask of the server for its coarse problem, and what it is told about the wait.
/// </summary>
[TestFixture]
public sealed class PararealCoarseProblemTests
{
    #region Constants

    private const long GIGABYTE = 1_000_000_000;

    #endregion

    #region Tests

    [Test]
    public void UpToTwelveGigabytesAreAllowedTest()
    {
        Assert.That(() => PararealCoarseProblem.RequireAllowed(Model(), 1, 12 * GIGABYTE), Throws.Nothing);
        Assert.That(() => PararealCoarseProblem.RequireAllowed(Model(), 1, 12 * GIGABYTE + 1),
            Throws.InvalidOperationException.With.Message.Contains("(80 x 72 x 90 nodes, coarsening 1) needs 12.0 GB on the server, more than the 12 GB"));
    }

    [TestCase(4, "ten minutes")]
    [TestCase(8, "twenty minutes")]
    [TestCase(12, "half an hour")]
    public void AWaitIsAnnouncedInWordsTest(int gigabytes, string time)
    {
        var wait = PararealCoarseProblem.DescribeWait(Model(), 1, gigabytes * GIGABYTE);

        Assert.That(wait, Does.Contain($"needs {gigabytes}.0 GB on the server and will keep it busy for about {time} before the first time slab"));
        Assert.That(wait, Does.Contain("no common factor of 2, 3 or 4"));
    }

    [Test]
    public void ASmallCoarseProblemIsNotWorthAWordTest()
    {
        Assert.That(PararealCoarseProblem.DescribeWait(Model(), 1, 4 * GIGABYTE - 1), Is.Null);
    }

    [Test]
    public void TheAdviceFitsTheCoarseningTest()
    {
        Assert.That(PararealCoarseProblem.DescribeWait(Model(), 2, 5 * GIGABYTE), Does.EndWith("A larger Coarsening, or a coarser grid, makes it cheaper."));
    }

    #endregion

    #region Tools

    private static SimulationModelDefinition Model()
    {
        return new SimulationModelDefinition { Nx = 80, Ny = 72, Nz = 90 };
    }

    #endregion
}
