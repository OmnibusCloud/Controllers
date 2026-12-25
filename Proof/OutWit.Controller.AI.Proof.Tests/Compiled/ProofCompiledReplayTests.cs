using System.Globalization;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// A project's modules replayed as a node replays them, with a stand-in of <c>leanchecker</c>
/// (<c>Compiled/fake_checker.py</c>, run by the machine's Python) that replays, as the real one does, every module of
/// its search path whose name begins with the module it is asked for. Every module is replayed exactly once, nested
/// names and roots beside each other included, and a module's ending is its own, under its own name.
/// </summary>
[TestFixture]
public sealed class ProofCompiledReplayTests
{
    #region Constants

    private const string SCRIPT = "fake_checker.py";
    private const string LOG = "replayed";
    private const string SHORT = "short";

    private static readonly string[] MODULES = ["Pro", "Pro.Basic", "Pro.Basic.Main", "ProExtra", "Other", "Other.Deep.Leaf"];

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;
    private string m_python = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        var python = ProofPoolFake.Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of a replay run the stand-in of leanchecker with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        m_python = python!;
        m_folder = new ProofProfileFolder();
        foreach (var module in new[] { "Init", "Init.Core" })
            Module(m_folder.In("toolchain", "lib", "lean"), module);

        foreach (var module in new[] { "Lib", "Lib.Algebra", "Lib.Algebra.Group" })
            Module(m_folder.In("library"), module);
    }

    [TearDown]
    public void TearDown()
    {
        m_folder?.Dispose();
    }

    #endregion

    #region Replay Tests

    [TestCase(1)]
    [TestCase(3)]
    public void EveryModuleIsReplayedExactlyOnceTest(int places)
    {
        foreach (var module in MODULES)
            Module(m_folder.In("files"), module);

        var replays = Run(MODULES, places);

        Assert.Multiple(() =>
        {
            Assert.That(Replayed(), Is.EquivalentTo(MODULES), "each module of the manifest replayed once, and nothing else");
            Assert.That(replays.Select(replay => replay.Module), Is.EqualTo(MODULES), "in the request's order");
            Assert.That(replays.Select(replay => (replay.Execution, replay.Outcome)), Is.All.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)));
            Assert.That(replays.Where(replay => replay.Aliased).Select(replay => replay.Module), Is.EquivalentTo(new[] { "Pro", "Pro.Basic", "Other" }),
                "only a module others' names begin with is replayed under a name of its own");
        });
    }

    [Test]
    public void AModuleTheKernelRejectsIsRejectedUnderItsOwnNameTest()
    {
        foreach (var module in MODULES)
            Module(m_folder.In("files"), module, module == "Pro.Basic" ? "reject:" + module : module);

        var replays = Run(MODULES, 1);
        var rejected = replays.Single(replay => replay.Module == "Pro.Basic");

        Assert.Multiple(() =>
        {
            Assert.That((rejected.Execution, rejected.Outcome, rejected.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "")));
            Assert.That(rejected.Message, Does.Contain("'Pro.Basic.foo'").And.Not.Contain(ProofCompiledReplay.ALIAS), "the message names the module, not the name it ran under");
            Assert.That(replays.Where(replay => replay.Module != "Pro.Basic").Select(replay => replay.Outcome), Is.All.EqualTo(ProofResultWords.ACCEPTED),
                "the other modules' endings are their own");
            Assert.That(Replayed(), Is.EquivalentTo(MODULES));
        });
    }

    [Test]
    public void AModuleLeanCannotLoadIsALoadErrorAndNoRejectionTest()
    {
        foreach (var module in MODULES)
            Module(m_folder.In("files"), module, module == "Other.Deep.Leaf" ? "unreadable" : module);

        var leaf = Run(MODULES, 1).Single(replay => replay.Module == "Other.Deep.Leaf");

        Assert.That((leaf.Execution, leaf.Outcome, leaf.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED, ProofCompiledEndings.LOAD_ERROR)));
    }

    // How often the machine had not the memory to read the library: once costs a second run, twice the module.
    [TestCase(1, ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)]
    [TestCase(2, ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)]
    public void AMachineShortOfMemoryForTheLibraryIsAskedOnceMoreAndGivesNoAnswerTest(int times, string execution, string outcome)
    {
        Module(m_folder.In("files"), "Pro");
        Directory.CreateDirectory(m_folder.In(LOG));
        File.WriteAllText(m_folder.In(LOG, SHORT), times.ToString(CultureInfo.InvariantCulture));

        var replay = Run(["Pro"], 1).Single();

        Assert.Multiple(() =>
        {
            Assert.That((replay.Execution, replay.Outcome, replay.Refusal), Is.EqualTo((execution, outcome, "")), "never a refusal of the project's files");
            Assert.That(File.ReadAllText(m_folder.In(LOG, SHORT)), Is.EqualTo("0"));
            if (times > 1)
                Assert.That(replay.Message, Does.Contain("<profile>/Lib/Algebra.olean.private").Or.Contain(@"<profile>\Lib\Algebra.olean.private"), "which file it was, without the machine's folder");
        });
    }

    [Test]
    public void AMachineThatCannotHoldTheCheckerIsTheNodesFaultTest()
    {
        Module(m_folder.In("files"), "Pro");

        var fault = Assert.Throws<ProofPackageException>(() => Run(["Pro"], 1, admission: new ProofDegreeFake(ProofDegreeFake.Linux(cores: 8, total: 4, available: 3)).Admission()))!;

        Assert.That(fault.Code, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT), "and no word about the module");
    }

    [Test]
    public void NoModuleRunsOnceTheBatchsTimeIsSpentTest()
    {
        foreach (var module in MODULES)
            Module(m_folder.In("files"), module);

        var replays = Run(MODULES, 1, TimeSpan.Zero);

        Assert.Multiple(() =>
        {
            Assert.That(replays.Select(replay => replay.Execution), Is.All.EqualTo(ProofResultWords.TIMEOUT));
            Assert.That(Directory.Exists(m_folder.In(LOG)), Is.False, "nothing was started");
        });
    }

    [Test]
    public void TheNameAModuleRunsUnderIsItsOwnUnlessAFolderHoldsItsNameTest()
    {
        Module(m_folder.In("files"), "Pro.Basic.Main");
        Module(m_folder.In("files"), "ProExtra");
        string[] roots = [m_folder.In("files"), m_folder.In("library")];

        Assert.Multiple(() =>
        {
            Assert.That(ProofCompiledReplay.AliasOf("Pro.Basic.Main", roots), Is.Null);
            Assert.That(ProofCompiledReplay.AliasOf("ProExtra", roots), Is.Null, "a name that merely begins with another's is no folder of it");
            Assert.That(ProofCompiledReplay.AliasOf("Pro", roots), Does.StartWith(ProofCompiledReplay.ALIAS));
            Assert.That(ProofCompiledReplay.AliasOf("Lib", roots), Is.EqualTo(ProofCompiledReplay.AliasOf("Lib", roots)).And.Not.EqualTo(ProofCompiledReplay.AliasOf("Pro", roots)));
        });
    }

    #endregion

    #region Tools

    private IReadOnlyList<ProofModuleReplay> Run(IReadOnlyList<string> modules, int places, TimeSpan? wallCap = null, ProofDegreeAdmission? admission = null)
    {
        var work = m_folder.In("work");
        Directory.CreateDirectory(work);
        var revision = new ProofLeanSetup
        {
            Root = m_folder.In("toolchain"),
            SearchPath = [m_folder.In("library")],
            Checker = m_python,
            CheckerArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Compiled", SCRIPT), m_folder.In(LOG)]
        };
        return ProofCompiledReplay.Run(new ProofCompiledReplayRequest
        {
            Revision = revision,
            Files = m_folder.In("files"),
            Modules = modules,
            Folder = work,
            WallCap = wallCap ?? TimeSpan.FromMinutes(5),
            Places = places
        }, admission ?? new ProofDegreeFake(ProofDegreeFake.Linux(cores: 8, total: 64, available: 64)).Admission(reread: TimeSpan.FromMilliseconds(50)), CancellationToken.None);
    }

    private IReadOnlyList<string> Replayed()
    {
        var log = m_folder.In(LOG);
        return Directory.Exists(log) ? Directory.GetFiles(log).Where(file => Path.GetFileName(file) != SHORT).Select(File.ReadAllText).ToList() : [];
    }

    /// <summary>A module's compiled files as the stand-in reads them: its .olean holds what it is to report.</summary>
    private static void Module(string root, string module, string? content = null)
    {
        var path = Path.Combine(root, module.Replace('.', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".olean", content ?? module);
        File.WriteAllText(path + ".olean.server", module);
    }

    #endregion
}
