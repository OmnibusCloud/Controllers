using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Documents;

/// <summary>
/// The script examples of the controller's README compile, with the controllers they use. An
/// example that does not is listed here with the reason, and the test fails when it compiles
/// after all: the list can only shrink.
/// </summary>
[TestFixture]
public sealed class SpecialReadmeTests
{
    #region Constants

    /// <summary>What the README calls the reader's own activities, and what stands for them here.</summary>
    private static readonly IReadOnlyDictionary<string, string> PLACEHOLDERS = new Dictionary<string, string>
    {
        ["ExpensiveCalculation1"] = "NewGuid",
        ["ExpensiveCalculation2"] = "NewGuid",
        ["MultiplyByTwo"] = "Int"
    };

    /// <summary>The examples that do not compile yet, by their first line, and why.</summary>
    private static readonly IReadOnlyDictionary<string, string> WAITING = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Job:ConditionalExample()"] = "the type is Bool, not Boolean",
        ["Job:LoopExample()"] = "the language has no arithmetic",
        ["Job:ForEachExample()"] = "the language has no arithmetic, and the activity is Int.Range",
        ["Job:TransformExample()"] = "the activities are Transform.ForEach and Int.Range",
        ["Job:DelayedExample()"] = "the activity is Delay",
        ["Job:ReturnExample(Int:input)"] = "the language has no arithmetic"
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
        Assert.That(Examples(), Has.Count.EqualTo(7));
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
        return ReadmeScripts.Read(RepositoryFiles.PathOf("Special", "OutWit.Controller.Special", "README.md"), PLACEHOLDERS);
    }

    #endregion
}
