using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Variables.Tests.Documents;

/// <summary>
/// The script examples of the controller's README compile, with the controllers they use. An
/// example that does not is listed here with the reason, and the test fails when it compiles
/// after all: the list can only shrink.
/// </summary>
[TestFixture]
public sealed class VariablesReadmeTests
{
    #region Constants

    /// <summary>The examples that do not compile yet, by their first line, and why.</summary>
    private static readonly IReadOnlyDictionary<string, string> WAITING = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Int:count = 42;"] = "the type is Bool, not Boolean",
        ["IntCollection:numbers = IntRange(0, 100);"] = "the activities are Int.Range and Double.Range",
        ["Job:Example()"] = "the type is Bool, not Boolean",
        ["Job:CollectionExample()"] = "the activity is Int.Range",
        ["Job:DistributedExample()"] = "ProcessingOptions needs a strategy"
    };

    #endregion

    #region Initialization

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        WitEngineSdk.Instance.Reload(false);
    }

    #endregion

    #region Tests

    [Test]
    public void TheReadmeHasItsExamplesTest()
    {
        Assert.That(Examples(), Has.Count.EqualTo(5));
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
        return ReadmeScripts.Read(RepositoryFiles.PathOf("Variables", "OutWit.Controller.Variables", "README.md"));
    }

    #endregion
}
