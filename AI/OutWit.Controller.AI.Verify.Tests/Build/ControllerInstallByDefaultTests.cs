using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Verify.Tests.Mock;

namespace OutWit.Controller.AI.Verify.Tests.Build;

/// <summary>
/// What the shared build files write into a controller's manifest for the project property
/// <c>ControllerInstallByDefault</c> (<c>GenerateControllerBuildArtifacts</c> in
/// <c>Build/OutWit.Controller.Manifest.targets</c>):
/// <list type="number">
/// <item>a controller that does not have the property, has it empty or has it <c>true</c> gets
/// the manifest it always got, byte for byte: nodes install it by default, and no manifest
/// written before the property existed changes;</item>
/// <item>a controller with <c>false</c> gets one more line, <c>"installByDefault": false</c>,
/// and nothing else moves;</item>
/// <item>any other value stops the build before a manifest is written: a typo must not ship a
/// controller as installed everywhere.</item>
/// </list>
/// Held on a controller project of its own (<see cref="ControllerInstallByDefaultProbe"/>).
/// </summary>
[TestFixture]
public sealed class ControllerInstallByDefaultTests
{
    #region Constants

    private const string FLAG = "installByDefault";
    // As the build writes the manifest's lines: without indentation.
    private const string FLAG_LINE = "\"installByDefault\": false,";
    private const string REFUSED = "ControllerInstallByDefault must be 'true' or 'false'";

    #endregion

    #region Fields

    private ControllerInstallByDefaultProbe m_probe = null!;

    // The manifest of the project without the property: what every controller got before.
    private byte[] m_plain = null!;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public void Setup()
    {
        var root = VerifyRigModules.SolutionRoot();
        if (root == null)
            VerifyRigModules.Missing("Solution root not found");

        m_probe = new ControllerInstallByDefaultProbe(root);

        var (code, output) = m_probe.Run(null);
        Assert.That(code, Is.Zero, "the manifest of a controller without the property is written:\n" + output);
        m_plain = File.ReadAllBytes(m_probe.Manifest);
    }

    [OneTimeTearDown]
    public void TearDown()
    {
        m_probe?.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public void AControllerWithoutThePropertyHasNoFlagInItsManifestTest()
    {
        var manifest = Text(m_plain);

        Assert.Multiple(() =>
        {
            Assert.That(manifest, Does.Not.Contain(FLAG), "a controller that says nothing is installed by default, and its manifest does not mention it");
            Assert.That(Parse(manifest).TryGetProperty(FLAG, out _), Is.False, "no such member in the manifest");
        });
    }

    [TestCase("", TestName = "{m}(empty)")]
    [TestCase("true", TestName = "{m}(true)")]
    [TestCase("True", TestName = "{m}(True)")]
    public void AControllerInstalledByDefaultKeepsItsManifestByteForByteTest(string value)
    {
        var (code, output) = m_probe.Run(value);

        Assert.That(code, Is.Zero, $"'{value}' means installed by default, and the build did not write a manifest:\n" + output);
        Assert.That(File.ReadAllBytes(m_probe.Manifest), Is.EqualTo(m_plain), "the manifest of a controller without the property, byte for byte");
    }

    [TestCase("false", TestName = "{m}(false)")]
    [TestCase("False", TestName = "{m}(False)")]
    public void AControllerOffByDefaultCarriesTheFlagAndNothingElseMovesTest(string value)
    {
        var (code, output) = m_probe.Run(value);

        Assert.That(code, Is.Zero, $"'{value}' is a value the build takes:\n" + output);

        var manifest = Text(File.ReadAllBytes(m_probe.Manifest));
        var lines = manifest.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        var withoutTheFlag = string.Join("\n", manifest.Split('\n').Where(line => line.TrimEnd('\r') != FLAG_LINE));

        Assert.Multiple(() =>
        {
            Assert.That(lines.Count(line => line == FLAG_LINE), Is.EqualTo(1), "one line says the controller is off by default:\n" + manifest);
            Assert.That(withoutTheFlag, Is.EqualTo(Text(m_plain)), "without that line it is the manifest of a controller that says nothing");

            var root = Parse(manifest);
            Assert.That(root.TryGetProperty(FLAG, out var flag), Is.True, "the manifest is JSON with the member");
            Assert.That(flag.ValueKind, Is.EqualTo(JsonValueKind.False), "a JSON false, not a string");
        });
    }

    [TestCase("no", TestName = "{m}(no)")]
    [TestCase("yes", TestName = "{m}(yes)")]
    [TestCase("0", TestName = "{m}(zero)")]
    [TestCase("1", TestName = "{m}(one)")]
    [TestCase("off", TestName = "{m}(off)")]
    [TestCase("on", TestName = "{m}(on)")]
    [TestCase("!true", TestName = "{m}(not true)")]
    [TestCase("falsetrue", TestName = "{m}(both)")]
    [TestCase("fals", TestName = "{m}(a typo)")]
    [TestCase("null", TestName = "{m}(null)")]
    public void AValueThatIsNeitherTrueNorFalseIsRefusedTest(string value)
    {
        var (code, output) = m_probe.Run(value);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.Not.Zero, $"'{value}' says neither that nodes install the controller by default nor that they do not, and the build went on:\n" + output);
            Assert.That(output, Does.Contain(REFUSED), "the build says what the property takes");
            Assert.That(File.Exists(m_probe.Manifest), Is.False, "no manifest is written for a refused value");
        });
    }

    #endregion

    #region Tools

    private static string Text(byte[] manifest)
    {
        return Encoding.UTF8.GetString(manifest);
    }

    private static JsonElement Parse(string manifest)
    {
        using var document = JsonDocument.Parse(manifest);
        return document.RootElement.Clone();
    }

    #endregion
}
