using OutWit.Controller.Grid.Tests.Mock;
using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Grid.Tests.Documents;

/// <summary>
/// The script examples of the controller's README compile, with the controllers they use. An
/// example that does not is listed here with the reason, and the test fails when it compiles
/// after all: the list can only shrink.
/// </summary>
[TestFixture]
public sealed class GridReadmeTests
{
    #region Constants

    /// <summary>What the README calls the reader's own activities, and what stands for them here.</summary>
    private static readonly IReadOnlyDictionary<string, string> PLACEHOLDERS = new Dictionary<string, string>
    {
        ["Transformer"] = "Object",
        ["Activity"] = "Object",
        ["ExpensiveCalculation"] = "Int",
        ["ProcessItem"] = "Int"
    };

    /// <summary>The examples that do not compile yet, by their first line, and why.</summary>
    private static readonly IReadOnlyDictionary<string, string> WAITING = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Job:DistributedExample()"] = "the activity is Int.Range",
        ["Job:ConfiguredDistribution()"] = "the activity is Int.Range, and ProcessingOptions needs a strategy",
        ["Job:MatrixProcessing(MatrixSparse:matrix)"] = "the activity is Int.Range, and an argument cannot be a call"
    };

    #endregion

    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        string controllers = TestControllers.FindPath() ?? throw new DirectoryNotFoundException("@Controllers directory not found");

        WitEngineSdk.Instance.Reload(false, null, controllers);
    }

    #endregion

    #region Tests

    [Test]
    public void TheReadmeHasItsExamplesTest()
    {
        Assert.That(Examples(), Has.Count.EqualTo(6));
        Assert.That(WAITING.Keys, Is.SubsetOf(Examples().Select(example => example.Title)), "an example that waits is no longer in the README");
    }

    [TestCaseSource(nameof(Examples))]
    public void AnExampleOfTheReadmeCompilesTest(ReadmeScripts.Example example)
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
        return ReadmeScripts.Read(RepositoryFiles.PathOf("Grid", "OutWit.Controller.Grid", "README.md"), PLACEHOLDERS);
    }

    #endregion
}
