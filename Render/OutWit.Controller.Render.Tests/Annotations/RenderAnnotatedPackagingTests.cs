using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Utils;
using TinyEXR;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// What the Render module carries for <c>Render.FrameBatch.Annotated</c>: the EXR reader, TinyEXR.NET 1.3.0,
/// beside the controller in the staged module and in its zip, with the notices of its terms held to the
/// package the build restored; the features; and the words of the format in the README.
/// </summary>
[TestFixture]
public sealed class RenderAnnotatedPackagingTests
{
    #region Constants

    private const string READER = "TinyEXR.NET";

    private const string READER_VERSION = "1.3.0";

    private const string NOTICES = "THIRD-PARTY-NOTICES.txt";

    private const string PROJECT_SUBPATH = "Render/OutWit.Controller.Render";

    #endregion

    #region Project Tests

    [Test]
    public void TheProjectReferencesTheReaderAndCarriesItInTheModuleTest()
    {
        var project = Project();

        Assert.Multiple(() =>
        {
            Assert.That(project.Descendants("PackageReference").Where(item => (string?)item.Attribute("Include") == READER).Select(item => (string?)item.Attribute("Version")),
                Is.EqualTo(new[] { READER_VERSION }));
            Assert.That(project.Descendants("ControllerModuleAssembly").Select(item => (string?)item.Attribute("Include")), Is.EqualTo(new[] { READER }));
            Assert.That(project.Descendants("ControllerModuleFile").Select(item => (string?)item.Attribute("Include")), Has.Some.EndsWith(NOTICES));
            Assert.That(typeof(ExrFile).Assembly.GetName().Version?.ToString(3), Is.EqualTo(READER_VERSION), "the reader the tests run on");
        });
    }

    [Test]
    public void TheFeaturesNameTheActivityTest()
    {
        var features = ((string?)Project().Descendants("ControllerFeatures").Single() ?? string.Empty).Split(';');

        Assert.That(features, Is.SupersetOf(new[] { "render-frame-batch-annotated", "exr-multilayer", "object-index-pass" }));
    }

    [Test]
    public void TheStagedModuleAndItsZipCarryTheReaderAndItsNoticesTest()
    {
        var controllers = RenderTestAssetPaths.FindControllersPath();
        Assert.That(controllers, Is.Not.Null, "no staged modules");
        var module = Path.Combine(controllers!, "render.module");

        var root = RenderTestAssetPaths.FindSolutionRoot()!;
        var zipPath = Path.Combine(root, "@Zips", "Debug", "render.zip");
        Assert.That(File.Exists(zipPath), Is.True, $"no module zip at @Zips/Debug");
        using var zip = ZipFile.OpenRead(zipPath);
        var entries = zip.Entries.Select(entry => entry.FullName.Replace('\\', '/')).ToList();
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(module, "controller.json")));

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(module, $"{READER}.dll")), Is.True, "the reader beside the controller");
            Assert.That(File.Exists(Path.Combine(module, NOTICES)), Is.True, "with its notices");
            Assert.That(entries, Does.Contain($"{READER}.dll").And.Contain(NOTICES), "and both in the module's zip");
            Assert.That(Sha256(File.ReadAllBytes(Path.Combine(module, $"{READER}.dll"))), Is.EqualTo(Sha256(File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, $"{READER}.dll")))),
                "the module's copy is the package's");
            Assert.That(manifest.RootElement.GetProperty("features").EnumerateArray().Select(item => item.GetString()), Does.Contain("render-frame-batch-annotated"));
        });
    }

    #endregion

    #region Notices Tests

    [Test]
    public void TheNoticesAreHeldToThePackageTheBuildRestoredTest()
    {
        var notices = Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(ProjectFolder(), NOTICES)));
        var package = Path.Combine(TestContext.CurrentContext.TestDirectory, "TinyExrPackage");
        var license = File.ReadAllText(Path.Combine(package, "LICENSE")).ReplaceLineEndings("\n");
        var packageNotices = File.ReadAllText(Path.Combine(package, "THIRD-PARTY-NOTICES")).ReplaceLineEndings("\n");
        var dll = File.ReadAllBytes(Path.Combine(TestContext.CurrentContext.TestDirectory, $"{READER}.dll"));

        Assert.Multiple(() =>
        {
            Assert.That(notices, Does.Not.Contain("\r"), "the same bytes on every checkout: the module's content digest covers the file");
            Assert.That(notices, Does.StartWith("THIRD-PARTY NOTICES\nThe module of the OmnibusCloud Render controller\n"));
            Assert.That(notices, Does.Contain($"  1. {READER} {READER_VERSION}: MIT, with the BSD-3-Clause notice of tinyexr\n"));
            Assert.That(notices, Does.Contain($"File:      {READER}.dll (lib/net8.0), as the package ships it (SHA-256 {Sha256(dll)})\n"),
                "the assembly beside the tests is the one the notices are about");
            Assert.That(notices, Does.Contain($"LICENSE (SHA-256 of the text: {Sha256(Encoding.UTF8.GetBytes(license))})\n\n{license}"), "the MIT licence, whole, held to its hash");
            Assert.That(notices, Does.Contain($"THIRD-PARTY-NOTICES (SHA-256 of the text: {Sha256(Encoding.UTF8.GetBytes(packageNotices))})\n\n{packageNotices}"),
                "the package's notices, whole, held to their hash");
            Assert.That(notices, Does.EndWith(packageNotices));
            Assert.That(packageNotices, Does.Contain("BSD 3-Clause License").And.Contain("Syoyo Fujita"), "tinyexr's BSD-3-Clause notice is among them");
            Assert.That(Regex.Matches(notices, @"^  \d+\. ", RegexOptions.Multiline), Has.Count.EqualTo(1), "one part in the list: the module carries nothing else of others");
            Assert.That(Regex.Matches(notices, @"^=+\n\d+\. ", RegexOptions.Multiline), Has.Count.EqualTo(1), "and one part below it");
        });
    }

    #endregion

    #region Readme Tests

    [Test]
    public void TheReadmeGivesEveryWordAndLimitOfTheFormatTest()
    {
        var readme = File.ReadAllText(Path.Combine(ProjectFolder(), "README.md"));

        Assert.Multiple(() =>
        {
            Assert.That(readme, Does.Contain("Render.FrameBatch.Annotated"));
            Assert.That(readme, Does.Contain(RenderAnnotationsWriter.SCHEMA));
            foreach (var word in RenderAnnotatedFault.All.Concat(RenderAnnotationStatus.All))
                Assert.That(readme, Does.Contain($"`{word}`"), word);
            Assert.That(readme, Does.Contain("256 MiB").And.Contain("64 MiB").And.Contain("1 MiB").And.Contain("4,096"));
        });
    }

    #endregion

    #region Tools

    private static string ProjectFolder()
    {
        var root = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(root, Is.Not.Null, "The solution root was not found.");
        return Path.Combine(root!, PROJECT_SUBPATH.Replace('/', Path.DirectorySeparatorChar));
    }

    private static XDocument Project()
    {
        return XDocument.Load(Path.Combine(ProjectFolder(), "OutWit.Controller.Render.csproj"));
    }

    private static string Sha256(byte[] data)
    {
        return Convert.ToHexStringLower(SHA256.HashData(data));
    }

    #endregion
}
