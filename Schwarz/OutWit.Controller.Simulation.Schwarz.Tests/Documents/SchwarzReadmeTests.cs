using OutWit.Controller.Simulation.Schwarz.Tests.Utils;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;
using Microsoft.Extensions.DependencyInjection;
using OutWit.Controller.Simulation.Schwarz.Tests.Mock;

namespace OutWit.Controller.Simulation.Schwarz.Tests.Documents;

/// <summary>
/// The script examples of both READMEs compile, with the controllers they use. An example that does
/// not is listed here with the reason, and the test fails when it compiles after all: the list can
/// only shrink.
/// </summary>
[TestFixture]
public sealed class SchwarzReadmeTests
{
    #region Constants

    /// <summary>The examples that do not compile yet, by their first line, and why.</summary>
    private static readonly IReadOnlyDictionary<string, string> WAITING = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Blob:field = SchwarzSolve(model, opts);"] = "a script cannot call another one: an application starts SchwarzSolve with the two values"
    };

    private static readonly string[] READMES = ["OutWit.Controller.Simulation.Schwarz", "OutWit.Controller.Simulation.Schwarz.Scripts"];

    #endregion

    #region Fields

    private string m_blobs = null!;

    #endregion

    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        m_blobs = Path.Combine(Path.GetTempPath(), $"witcloud_schwarz_readme_{Guid.NewGuid():N}");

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

        Assert.That(examples, Has.Count.EqualTo(3));
        Assert.That(WAITING.Keys, Is.SubsetOf(examples), "an example that waits is no longer in a README");
    }

    [TestCaseSource(nameof(Examples))]
    public void AnExampleOfAReadmeCompilesTest(ReadmeScripts.Example example)
    {
        if (WAITING.TryGetValue(example.Title, out string? reason))
            Assert.That(() => WitEngineSdk.Instance.Compile(example.Script), Throws.Exception, $"{example} compiles now: take it off the list (it waited for: {reason})");
        else
            Assert.That(() => WitEngineSdk.Instance.Compile(example.Script), Throws.Nothing, $"{example}");
    }

    #endregion

    #region Tools

    private static IReadOnlyList<ReadmeScripts.Example> Examples()
    {
        return READMES.SelectMany(project => ReadmeScripts.Read(RepositoryFiles.PathOf("Schwarz", project, "README.md"))).ToList();
    }

    #endregion
}
