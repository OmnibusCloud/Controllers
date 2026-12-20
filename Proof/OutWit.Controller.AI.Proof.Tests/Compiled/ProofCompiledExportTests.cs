using System.Text.Json;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// The export of a project's compiled files with a stand-in of the revision's exporter: what the project's files come to
/// is an answer, what the machine lacks is none. A run the machine ended is made once more, a file of the library that
/// cannot be read is never said of the project, and a machine without the memory is the node's fault.
/// </summary>
[TestFixture]
public sealed class ProofCompiledExportTests
{
    #region Constants

    private const string THEOREM = "sum_true";

    private const string ORDERS = "orders.json";

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        Directory.CreateDirectory(m_folder.In("library"));
        Directory.CreateDirectory(m_folder.In("files"));
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Machine Tests

    [Test]
    public void AnExporterTheMachineEndedIsRunOnceMoreTest()
    {
        var result = Run(new Dictionary<string, object> { ["payload"] = Payload(), ["first"] = new Dictionary<string, object> { ["stderr"] = Unread("library", "Mathlib.olean.private"), ["exit"] = 1 } });

        Assert.Multiple(() =>
        {
            Assert.That(result.Refusal, Is.Empty);
            Assert.That(result.Precheck, Is.Not.Null, "the second run's export is there, and was looked at");
            Assert.That(Runs(), Is.EqualTo("2"));
        });
    }

    // A file of the library, twice; a file of the project, which is its own matter at once.
    [TestCase("library", "Mathlib.olean.private", ProofResultWords.CRASHED, "", "2")]
    [TestCase("files", "Pro.olean", ProofResultWords.COMPLETED, ProofCompiledEndings.LOAD_ERROR, "1")]
    public void AFileThatCannotBeReadIsSaidOfWhoseItIsTest(string folder, string file, string execution, string refusal, string runs)
    {
        var result = Run(new Dictionary<string, object> { ["stderr"] = Unread(folder, file), ["exit"] = 1 });

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Refusal), Is.EqualTo((execution, refusal)));
            Assert.That(result.Message, Does.Not.Contain(m_folder.Path));
            Assert.That(Runs(), Is.EqualTo(runs));
        });
    }

    [Test]
    public void AMachineThatCannotHoldTheExporterIsTheNodesFaultTest()
    {
        var fault = Assert.Throws<ProofPackageException>(() => Run(new Dictionary<string, object> { ["payload"] = Payload() }, new ProofDegreeFake(ProofDegreeFake.Linux(cores: 8, total: 4, available: 3)).Admission()))!;

        Assert.That(fault.Code, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT), "and no word about the project");
    }

    #endregion

    #region Tools

    private ProofCompiledExportResult Run(Dictionary<string, object> orders, ProofDegreeAdmission? admission = null)
    {
        var python = ProofPoolFake.Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of an export run the stand-in of leanexport with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        File.WriteAllText(m_folder.In(ORDERS), JsonSerializer.Serialize(orders));
        var revision = new ProofLeanSetup
        {
            Root = m_folder.In("toolchain"), SearchPath = [m_folder.In("library")], Exporter = python!,
            ExporterArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Lean", "fake_export.py"), "--orders=" + m_folder.In(ORDERS)]
        };
        return ProofCompiledExport.Run(new ProofCompiledExportRequest
        {
            Revision = revision,
            Checker = new ProofLeanSetup { Root = m_folder.In("toolchain"), Comparator = m_folder.In("no-such-program") },
            Files = m_folder.In("files"),
            Folder = m_folder.In("export"),
            SolutionModule = "Pro",
            Theorems = [THEOREM],
            Policy = ProofConfirmPolicy.Of(ProofAxioms.STANDARD, allowNative: false),
            Lean = ProofExportBuilder.LEAN,
            LeanGithash = ProofExportBuilder.GITHASH,
            Challenge = Payload(),
            ChallengeBytes = new FileInfo(Payload()).Length,
            ArchiveBytes = 1_000,
            WallCap = TimeSpan.FromMinutes(2)
        }, admission ?? new ProofDegreeFake(ProofDegreeFake.Linux(cores: 8, total: 64, available: 64)).Admission(reread: TimeSpan.FromMilliseconds(50)), CancellationToken.None);
    }

    /// <summary>The bytes the stand-in writes: an export the pre-check reads.</summary>
    private string Payload()
    {
        var path = m_folder.In("payload.ndjson");
        if (!File.Exists(path))
            File.WriteAllBytes(path, ProofExportSample.Base().Export.ToBytes());

        return path;
    }

    private string Unread(string folder, string file)
    {
        return $"{ProofLeanReadFailures.UNCAUGHT}failed to read file '{Path.Combine(m_folder.In(folder), file)}'\n";
    }

    private string Runs()
    {
        return File.ReadAllText(m_folder.In("export", "fake_export_runs.txt"));
    }

    #endregion
}
