using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Special.Tests.Documents;

/// <summary>
/// The script examples of the controller's README compile, with the controllers they use.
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
    }

    [TestCaseSource(nameof(Examples))]
    public void AnExampleOfTheReadmeCompilesTest(ReadmeScripts.Example example)
    {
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
