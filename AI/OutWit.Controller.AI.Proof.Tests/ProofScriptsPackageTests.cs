using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The scripts package (<c>OutWit.Controller.AI.Proof.Scripts</c>): it packs the scripts the controller's
/// folder holds, and will depend on the controller by a half-open range from the first version a feed has, up
/// to the next major. No version of the controller is published, so the reference is a comment until one is;
/// and the controller's manifest names the modules its scripts need.
/// </summary>
[TestFixture]
public sealed class ProofScriptsPackageTests
{
    #region Constants

    private const string PROJECT = "AI/OutWit.Controller.AI.Proof.Scripts/OutWit.Controller.AI.Proof.Scripts.csproj";
    private const string CONTROLLER_PROJECT = "AI/OutWit.Controller.AI.Proof/OutWit.Controller.AI.Proof.csproj";
    private const string TARGETS = "AI/OutWit.Controller.AI.Proof.Scripts/build/OutWit.Controller.AI.Proof.Scripts.targets";
    private const string SCRIPTS = "AI/OutWit.Controller.AI.Proof/Scripts";
    private const string CONTROLLER = "OutWit.Controller.AI.Proof";
    private const string REFERENCE = $"<PackageReference Include=\"{CONTROLLER}\"";

    /// <summary>The first version of the controller a feed will have. Moves before the release when it is another.</summary>
    private static readonly Version FIRST_RELEASE = new(1, 0, 0);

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

    [Test]
    public void TheReferenceToTheControllerWaitsForItsFirstReleaseTest()
    {
        var text = Read(PROJECT);
        var range = Regex.Match(text, Regex.Escape(REFERENCE) + "\\s+Version=\"\\[(?<from>[0-9.]+),\\s*(?<to>[0-9.]+)\\)\"");
        var published = Version.Parse(Regex.Match(Read(CONTROLLER_PROJECT), "<Version>(?<version>[^<]+)</Version>").Groups["version"].Value) >= FIRST_RELEASE;
        var commented = text.LastIndexOf("<!--", range.Index, StringComparison.Ordinal) > text.LastIndexOf("-->", range.Index, StringComparison.Ordinal);

        Assert.That(range.Success, Is.True, "the range stands in the project");
        Assert.Multiple(() =>
        {
            Assert.That(Version.Parse(range.Groups["from"].Value), Is.EqualTo(FIRST_RELEASE));
            Assert.That(Version.Parse(range.Groups["to"].Value), Is.EqualTo(new Version(FIRST_RELEASE.Major + 1, 0, 0)), "up to the next major, exclusive");
            Assert.That(commented || published, Is.True, "a reference to a version no feed has breaks every restore");
        });
    }

    [Test]
    public void TheManifestNamesTheModulesTheScriptsNeedTest()
    {
        var module = Path.Combine(ProofRigModules.Stage("engine", ProofRigModules.ENGINE), ProofRigModules.PROOF);
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(module, "controller.json")));
        var named = manifest.RootElement.GetProperty("dependencies").EnumerateObject().ToDictionary(dependency => dependency.Name, dependency => dependency.Value.GetString());

        Assert.That(named, Is.EquivalentTo(new Dictionary<string, string?> { ["Variables"] = "1.0.0", ["Grid"] = "1.4.0" }));
    }

    #endregion

    #region Tools

    private static string Read(string relative)
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), relative));
    }

    #endregion
}
