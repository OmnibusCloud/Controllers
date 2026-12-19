using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The scripts package (<c>OutWit.Controller.AI.Proof.Scripts</c>): it packs the scripts the controller's folder holds,
/// and will depend on the controller by a half-open range from the first version its scripts run on, 1.0.2, to the
/// next major. No version of the controller is on a feed yet, so the reference waits in the project as a comment until the first publication;
/// and the controller's manifest names the modules its scripts need, and that the controller is installed only on the
/// machines it was accepted for.
/// </summary>
[TestFixture]
public sealed class ProofScriptsPackageTests
{
    #region Constants

    private const string PROJECT = "Proof/OutWit.Controller.AI.Proof.Scripts/OutWit.Controller.AI.Proof.Scripts.csproj";
    private const string CONTROLLER_PROJECT = "Proof/OutWit.Controller.AI.Proof/OutWit.Controller.AI.Proof.csproj";
    private const string TARGETS = "Proof/OutWit.Controller.AI.Proof.Scripts/build/OutWit.Controller.AI.Proof.Scripts.targets";
    private const string SCRIPTS = "Proof/OutWit.Controller.AI.Proof/Scripts";
    private const string CONTROLLER = "OutWit.Controller.AI.Proof";

    /// <summary>
    /// The first version of the controller the scripts run on: <c>ProofRun</c>'s second round of the challenges is a fan-out of 1.0.5. Moves
    /// before the release when the first version a feed has is a later one.
    /// </summary>
    private static readonly Version FIRST_RELEASE = new(1, 0, 5);

    #endregion

    #region Tests

    [Test]
    public void ThePackageIsTheScriptsAndTheirTargetsTest()
    {
        var text = Read(PROJECT);
        var scripts = Directory.GetFiles(Path.Combine(ProofTestPaths.SolutionRoot(), SCRIPTS)).Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(scripts, Is.EqualTo(new[] { "ProofPreflight.wit", "ProofPrepareProfile.wit", "ProofReplay.wit", "ProofReplayPreflight.wit", "ProofRun.wit", "ProofRuntimeDiagnostics.wit" }));
            Assert.That(text, Does.Contain("<None Include=\"..\\OutWit.Controller.AI.Proof\\Scripts\\*.wit\""));
            Assert.That(text, Does.Contain("PackagePath=\"content/scripts/\""));
            Assert.That(File.Exists(Path.Combine(ProofTestPaths.SolutionRoot(), TARGETS)), Is.True, "what puts the scripts into a consumer's output");
        });
    }

    /// <summary>
    /// The reference waits as a comment: a reader of the XML finds no reference to the controller in the project, and the
    /// comment holds it with the range from the first release to the next major, which takes the version this build makes.
    /// A reference to a version no feed has would break every restore of the project and of the solution.
    /// </summary>
    [Test]
    public void TheReferenceToTheControllerWaitsForItsFirstReleaseTest()
    {
        var project = XDocument.Parse(Read(PROJECT));
        var live = project.Descendants("PackageReference").Where(reference => (string?)reference.Attribute("Include") == CONTROLLER).ToList();
        var waiting = project.DescendantNodes().OfType<XComment>()
            .Select(comment => Regex.Match(comment.Value, "<PackageReference\\s+Include=\"" + Regex.Escape(CONTROLLER) + "\"\\s+Version=\"\\[(?<from>[0-9.]+),\\s*(?<to>[0-9.]+)\\)\"\\s*/>"))
            .Where(match => match.Success)
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(live, Is.Empty, "no version of the controller is on a feed: a live reference breaks every restore");
            Assert.That(waiting, Has.Count.EqualTo(1), "the reference waits in the project as a comment, once");
        });

        var range = waiting[0];
        var built = Version.Parse(Regex.Match(Read(CONTROLLER_PROJECT), "<Version>(?<version>[^<]+)</Version>").Groups["version"].Value);
        Assert.Multiple(() =>
        {
            Assert.That(Version.Parse(range.Groups["from"].Value), Is.EqualTo(FIRST_RELEASE));
            Assert.That(Version.Parse(range.Groups["to"].Value), Is.EqualTo(new Version(FIRST_RELEASE.Major + 1, 0, 0)), "up to the next major, exclusive");
            Assert.That(built, Is.GreaterThanOrEqualTo(FIRST_RELEASE).And.LessThan(new Version(FIRST_RELEASE.Major + 1, 0, 0)), "the range takes the controller this build makes");
        });
    }

    [Test]
    public void TheManifestNamesTheModulesTheScriptsNeedTest()
    {
        var module = Path.Combine(ProofRigModules.Stage("engine", ProofRigModules.ENGINE), ProofRigModules.PROOF);
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(module, "controller.json")));
        var named = manifest.RootElement.GetProperty("dependencies").EnumerateObject().ToDictionary(dependency => dependency.Name, dependency => dependency.Value.GetString());
        var installed = manifest.RootElement.TryGetProperty("installByDefault", out var flag) ? flag.ValueKind : JsonValueKind.Undefined;

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.EquivalentTo(new Dictionary<string, string?> { ["Variables"] = "1.0.0", ["Grid"] = "1.4.0" }));
            Assert.That(installed, Is.EqualTo(JsonValueKind.False), "a cloud installs the controller only on the machines it was accepted for");
        });
    }

    #endregion

    #region Tools

    private static string Read(string relative)
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), relative));
    }

    #endregion
}
