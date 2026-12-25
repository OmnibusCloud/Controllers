using OutWit.Controller.Testing;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Matrices.Tests.Documents;

/// <summary>
/// The script examples of the controller's README compile, with the controllers they use.
/// </summary>
[TestFixture]
public sealed class MatricesReadmeTests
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
        Assert.That(Examples(), Has.Count.EqualTo(4));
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
        return ReadmeScripts.Read(RepositoryFiles.PathOf("Matrices", "OutWit.Controller.Matrices", "README.md"));
    }

    #endregion
}
