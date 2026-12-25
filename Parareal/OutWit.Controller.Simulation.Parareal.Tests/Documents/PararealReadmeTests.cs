using OutWit.Controller.Simulation.Parareal.Tests.Utils;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;
using Microsoft.Extensions.DependencyInjection;
using OutWit.Controller.Simulation.Parareal.Tests.Mock;

namespace OutWit.Controller.Simulation.Parareal.Tests.Documents;

/// <summary>
/// The script examples of both READMEs compile, with the controllers they use.
/// </summary>
[TestFixture]
public sealed class PararealReadmeTests
{
    #region Constants

    private static readonly string[] READMES = ["OutWit.Controller.Simulation.Parareal", "OutWit.Controller.Simulation.Parareal.Scripts"];

    #endregion

    #region Fields

    private string m_blobs = null!;

    #endregion

    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        m_blobs = Path.Combine(Path.GetTempPath(), $"witcloud_parareal_readme_{Guid.NewGuid():N}");

        // The activities take a blob service from their host: without one the module does not load.
        WitEngineSdk.Instance.Reload(
            useIsolatedContext: false,
            logger: new TestLog(),
            moduleFolder: SimulationTestPaths.ControllersPath(),
            configureServices: services => services.AddSingleton<IWitBlobService>(new SimulationTestBlobService(m_blobs)));
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        Directory.Delete(m_blobs, recursive: true);
    }

    #endregion

    #region Tests

    [Test]
    public void TheReadmesHaveTheirExamplesTest()
    {
        var examples = Examples().Select(example => example.Title).ToList();

        Assert.That(examples, Is.EqualTo(new[] { "Job:PararealSolve(Blob:model, PararealOptions:opts)" }));
    }

    [TestCaseSource(nameof(Examples))]
    public void AnExampleOfAReadmeCompilesTest(ReadmeScripts.Example example)
    {
        Assert.That(() => WitEngineSdk.Instance.Compile(example.Script), Throws.Nothing, $"{example}");
    }

    #endregion

    #region Tools

    private static IReadOnlyList<ReadmeScripts.Example> Examples()
    {
        return READMES.SelectMany(project => ReadmeScripts.Read(RepositoryFiles.PathOf("Parareal", project, "README.md"))).ToList();
    }

    #endregion
}
