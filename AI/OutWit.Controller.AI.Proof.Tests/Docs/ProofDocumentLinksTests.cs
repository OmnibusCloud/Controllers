using System.Text.Json;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// The documents the packages carry are read where the package is: on a package's page and in the
/// package's folder, where a relative link leads nowhere. So every link of them is an address of the
/// repository (or an anchor of the page), every such address leads to a file or a folder the
/// repository has on main, and every anchor to a heading the file has. The schemas' <c>$id</c> is a
/// name, not an address, and the name is the schema's place in the repository; the controller packs
/// every page and schema of its <c>docs/</c>.
/// </summary>
[TestFixture]
public sealed class ProofDocumentLinksTests
{
    #region Constants

    private const string REPOSITORY = "https://github.com/OmnibusCloud/Controllers/";
    private const string CONTROLLER_PROJECT = "AI/OutWit.Controller.AI.Proof/OutWit.Controller.AI.Proof.csproj";
    private const string DOCS = "AI/OutWit.Controller.AI.Proof/docs";
    private const string MODEL_DOCS = "AI/OutWit.Controller.AI.Proof.Model/docs";

    /// <summary>The documents the three packages carry: the controller's README and its two pages, the model package's README, the scripts package's README.</summary>
    private static readonly string[] PACKED =
    [
        "AI/OutWit.Controller.AI.Proof/README.md", DOCS + "/application.md", DOCS + "/capabilities.md", "AI/OutWit.Controller.AI.Proof.Model/README.md",
        "AI/OutWit.Controller.AI.Proof.Scripts/README.md"
    ];

    #endregion

    #region Link Tests

    [Test]
    public void PackedDocumentsLinkOnlyToAddressesTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var document in PACKED)
            {
                foreach (var link in ProofMarkdown.Links(ProofMarkdown.Read(document)))
                    Assert.That(link.StartsWith("https://", StringComparison.Ordinal) || link.StartsWith('#'), Is.True, $"{document}: '{link}' leads nowhere in a package");
            }
        });
    }

    [Test]
    public void EveryLinkLeadsToItsFileAndHeadingTest()
    {
        var checkedLinks = 0;

        Assert.Multiple(() =>
        {
            foreach (var document in PACKED)
            {
                var text = ProofMarkdown.Read(document);
                foreach (var link in ProofMarkdown.Links(text))
                {
                    if (link.StartsWith('#'))
                    {
                        Assert.That(ProofMarkdown.Anchors(text), Does.Contain(link[1..]), $"{document}: the heading of '{link}'");
                        continue;
                    }

                    if (!link.StartsWith(REPOSITORY, StringComparison.Ordinal))
                        continue;

                    var address = Regex.Match(link, $"^{Regex.Escape(REPOSITORY)}(?<kind>blob|tree)/main/(?<path>[^#]+)(#(?<anchor>.+))?$");
                    Assert.That(address.Success, Is.True, $"{document}: '{link}' is an address of a file or a folder on main");
                    if (!address.Success)
                        continue;

                    checkedLinks++;
                    var path = ProofMarkdown.PathOf(address.Groups["path"].Value);
                    var folder = address.Groups["kind"].Value == "tree";
                    Assert.That(folder ? Directory.Exists(path) : File.Exists(path), Is.True, $"{document}: '{link}' leads to nothing in the repository");

                    if (address.Groups["anchor"].Success && File.Exists(path))
                        Assert.That(ProofMarkdown.Anchors(ProofMarkdown.Read(address.Groups["path"].Value)), Does.Contain(address.Groups["anchor"].Value), $"{document}: the heading of '{link}'");
                }
            }

            Assert.That(checkedLinks, Is.GreaterThan(30), "the packed documents link into the repository");
        });
    }

    #endregion

    #region Schema Tests

    [Test]
    public void EverySchemaIdIsItsPlaceTest()
    {
        var schemas = Directory.GetFiles(ProofMarkdown.PathOf(DOCS), "*.schema.json").Select(file => $"{DOCS}/{Path.GetFileName(file)}")
            .Concat(Directory.GetFiles(ProofMarkdown.PathOf(MODEL_DOCS), "*.schema.json").Select(file => $"{MODEL_DOCS}/{Path.GetFileName(file)}")).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(schemas, Has.Count.EqualTo(10), "the seven documents' schemas and the three of what a lab writes");
            foreach (var schema in schemas)
            {
                using var document = JsonDocument.Parse(ProofMarkdown.Read(schema));
                Assert.That(document.RootElement.GetProperty("$id").GetString(), Is.EqualTo(REPOSITORY + schema), $"{schema}: its name is its place in the repository");
            }
        });
    }

    [Test]
    public void TheControllerPacksEveryPageSchemaAndExampleOfItsDocsTest()
    {
        var project = ProofMarkdown.Read(CONTROLLER_PROJECT);
        var packed = Regex.Matches(project, "<None Update=\"docs\\\\(?<file>[^\"*]+)\" Pack=\"true\" PackagePath=\"docs\\\\(?<path>[^\"]+)\" />")
            .Where(match => match.Groups["file"].Value == match.Groups["path"].Value).Select(match => match.Groups["file"].Value);
        var files = Directory.GetFiles(ProofMarkdown.PathOf(DOCS)).Select(Path.GetFileName);

        Assert.Multiple(() =>
        {
            Assert.That(packed, Is.EquivalentTo(files), "every page and schema of docs/ is packed under docs/, and nothing beside them");
            Assert.That(project, Does.Contain("<None Update=\"docs\\examples\\*\" Pack=\"true\" PackagePath=\"docs\\examples\\\" />"), "and the examples");
        });
    }

    #endregion
}
