using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The scripts package (<c>OutWit.Controller.AI.Proof.Scripts</c>): it packs the scripts the controller's folder holds,
/// and depends on the controller by a half-open range from its first release, 1.0.0, to the next major, with the
/// controller's build assets let through, so that a project that takes the scripts has the controller's module staged
/// beside them; and the controller's manifest names the modules its scripts need, and that the controller is installed
/// only on the machines it was accepted for.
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
    private const string PRIVATE_ASSETS = "PrivateAssets";

    /// <summary>What NuGet keeps from a consumer when a reference names no private assets of its own.</summary>
    private const string DEFAULT_PRIVATE_ASSETS = "contentfiles;analyzers;build";

    /// <summary>The first version of the controller a feed has.</summary>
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

    /// <summary>
    /// The reference is an element of the project, not a comment: a reader of the XML finds it, with the range from the
    /// first release to the next major, which takes the version this build makes. The controller's build assets reach the
    /// consumer: they are what stages its module.
    /// </summary>
    [Test]
    public void TheScriptsTakeTheControllerFromItsFirstReleaseTest()
    {
        var references = XDocument.Parse(Read(PROJECT)).Descendants("PackageReference").Where(reference => (string?)reference.Attribute("Include") == CONTROLLER).ToList();
        Assert.That(references, Has.Count.EqualTo(1), "the reference to the controller is a part of the project, once");

        var reference = references[0];
        var range = Regex.Match((string?)reference.Attribute("Version") ?? "", "^\\[(?<from>[0-9.]+),\\s*(?<to>[0-9.]+)\\)$");
        Assert.That(range.Success, Is.True, "a half-open range");

        var built = Version.Parse(Regex.Match(Read(CONTROLLER_PROJECT), "<Version>(?<version>[^<]+)</Version>").Groups["version"].Value);
        var held = ((string?)reference.Attribute(PRIVATE_ASSETS) ?? reference.Element(PRIVATE_ASSETS)?.Value ?? DEFAULT_PRIVATE_ASSETS)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var buildHeld = held.Any(asset => asset.Equals("build", StringComparison.OrdinalIgnoreCase) || asset.Equals("all", StringComparison.OrdinalIgnoreCase));
        Assert.Multiple(() =>
        {
            Assert.That(Version.Parse(range.Groups["from"].Value), Is.EqualTo(FIRST_RELEASE));
            Assert.That(Version.Parse(range.Groups["to"].Value), Is.EqualTo(new Version(FIRST_RELEASE.Major + 1, 0, 0)), "up to the next major, exclusive");
            Assert.That(built, Is.GreaterThanOrEqualTo(FIRST_RELEASE).And.LessThan(new Version(FIRST_RELEASE.Major + 1, 0, 0)), "the range takes the controller this build makes");
            Assert.That(buildHeld, Is.False, $"the controller's build assets, which stage its module, reach the consumer; held back: {string.Join(';', held)}");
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
