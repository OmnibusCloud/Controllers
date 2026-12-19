using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Variables.Tests.Documents;

/// <summary>
/// The script examples of the controller's README compile, with the controllers they use.
/// </summary>
[TestFixture]
public sealed class VariablesReadmeTests
{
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
        return ReadmeScripts.Read(RepositoryFiles.PathOf("Variables", "OutWit.Controller.Variables", "README.md"));
    }

    #endregion
}
