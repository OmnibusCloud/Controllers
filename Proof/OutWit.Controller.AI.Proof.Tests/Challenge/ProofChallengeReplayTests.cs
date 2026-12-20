using System.Text.Json;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Challenge;

/// <summary>
/// A replay challenge's export as a node makes it, without Lean: a stand-in of <c>lean</c> (<c>Challenge/fake_lean.py</c>),
/// which writes a module of the module system in its parts as Lean does and finds the imports on its search path, and the
/// stand-in of the exporter (<c>Lean/fake_export.py</c>). Each module is written verbatim under its name into a folder of
/// its own, and elaborated there with the library and the earlier modules' folders on its search path; a module of the
/// module system whose parts were not written was not elaborated as one; and on Linux every program starts in the
/// sandbox, bound read-only to what it reads and writable only in its own folder.
/// </summary>
[TestFixture]
public sealed class ProofChallengeReplayTests
{
    #region Constants

    private const string BASIC = "Sample.Basic";
    private const string CHALLENGE = "Sample.Challenge";
    private const string THEOREM = "sum_true";

    /// <summary>The file that tells the stand-in of the exporter what to write, beside the challenge's folder.</summary>
    private const string ORDERS = "fake_export_orders.json";

    private const string BASIC_TEXT = "/- The definitions. -/\nmodule\n\npublic import Mathlib\n\n@[expose] public section\n\ndef two : Nat := 2\n";
    private const string CHALLENGE_TEXT = "module\n\npublic import Mathlib\npublic import Sample.Basic\n\ntheorem sum_true : two = 2 := sorry\n";

    #endregion

    #region Fields

    private string m_folder = null!;
    private string m_python = null!;
    private ProofLeanSetup m_revision = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        var python = ProofPoolFake.Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of a challenge's export run the stand-ins of lean and of the exporter with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        m_python = python!;
        m_folder = Path.Combine(Path.GetTempPath(), "proof-challenge-" + Guid.NewGuid().ToString("N"));
        var library = Path.Combine(m_folder, "library");
        Directory.CreateDirectory(Path.Combine(m_folder, "toolchain", "bin"));
        Directory.CreateDirectory(library);
        File.WriteAllText(Path.Combine(library, "Mathlib.olean"), "library");
        m_revision = new ProofLeanSetup
        {
            Root = Path.Combine(m_folder, "toolchain"),
            SearchPath = [library],
            Exporter = m_python,
            // The exporter's folder is emptied before it runs: its orders lie beside the challenge's folder.
            ExporterArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Lean", "fake_export.py"), "--orders=" + Path.Combine(m_folder, ORDERS)]
        };
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            if (m_folder != null && Directory.Exists(m_folder))
                Directory.Delete(m_folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    #endregion

    #region Elaboration Tests

    [Test]
    public void EachModuleIsElaboratedVerbatimInAFolderOfItsOwnUnderItsNameTest()
    {
        var request = Request((BASIC, BASIC_TEXT), (CHALLENGE, CHALLENGE_TEXT));

        var result = Run(request);

        var first = Path.Combine(request.Folder, ProofChallengeReplay.MODULE_FOLDER + "0");
        var second = Path.Combine(request.Folder, ProofChallengeReplay.MODULE_FOLDER + "1");
        var basic = Ran(first);
        var challenge = Ran(second);
        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, "")), result.Message);
            Assert.That(File.ReadAllText(Path.Combine(first, "Sample", "Basic.lean")), Is.EqualTo(BASIC_TEXT), "the text as it came");
            Assert.That(File.ReadAllText(Path.Combine(second, "Sample", "Challenge.lean")), Is.EqualTo(CHALLENGE_TEXT));
            Assert.That(IsFolder(basic.Folder, first), Is.True, $"each module in its own folder: {basic.Folder}");
            Assert.That(basic.Path, Is.EqualTo(new[] { m_revision.SearchPath[0] }), "the first module reads the library alone");
            Assert.That(challenge.Path, Is.EqualTo(new[] { m_revision.SearchPath[0], first }), "a later one the library and the earlier modules' folders");
            Assert.That(challenge.Arguments.TakeLast(3), Is.EqualTo(new[] { "-o", Path.Combine("Sample", "Challenge.olean"), Path.Combine("Sample", "Challenge.lean") }),
                "the module's name is its path below its folder");
            Assert.That(ProofChallengeReplay.Written(second, Path.Combine("Sample", "Challenge"), isModuleSystem: true), Is.True, "in the module system's parts");
            Assert.That(result.Path, Is.EqualTo(Path.Combine(request.Folder, ProofChallengeReplay.FILE)));
            Assert.That(result.Precheck!.IsAccepted, Is.True);
            Assert.That(result.Sandbox, Is.EqualTo(ProofResultWords.NONE), "no means: no sandbox");
        });
    }

    [Test]
    public void TheExporterReadsEveryModuleOfTheChallengeFromItsFolderTest()
    {
        var request = Request((BASIC, BASIC_TEXT), (CHALLENGE, CHALLENGE_TEXT));

        Run(request);

        var exported = Path.Combine(request.Folder, ProofChallengeReplay.EXPORT_FOLDER);
        var arguments = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(Path.Combine(exported, "fake_export_args.json")))!;
        var environment = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(exported, "fake_export_env.json")))!;
        Assert.Multiple(() =>
        {
            Assert.That(arguments.Take(2), Is.EqualTo(new[] { CHALLENGE, "--" }), "the last module");
            Assert.That(arguments, Does.Contain(THEOREM));
            Assert.That(environment[ProofLeanEnvironment.LEAN_PATH].Split(Path.PathSeparator), Is.EqualTo(new[]
            {
                m_revision.SearchPath[0], Path.Combine(request.Folder, ProofChallengeReplay.MODULE_FOLDER + "0"), Path.Combine(request.Folder, ProofChallengeReplay.MODULE_FOLDER + "1"), exported
            }));
        });
    }

    [Test]
    public void APlainFileIsElaboratedAsAPlainFileTest()
    {
        var result = Run(Request((CHALLENGE, "import Mathlib\n\ntheorem sum_true : 2 = 2 := sorry\n")));

        var folder = Path.Combine(m_folder, "challenge", ProofChallengeReplay.MODULE_FOLDER + "0");
        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.COMPLETED), result.Message);
            Assert.That(File.Exists(Path.Combine(folder, "Sample", "Challenge.olean")), Is.True);
            Assert.That(File.Exists(Path.Combine(folder, "Sample", "Challenge.olean.private")), Is.False, "Lean writes a plain file's module whole");
        });
    }

    [Test]
    public void AModuleOfTheModuleSystemElaboratedAsAPlainFileEndsTheCopyTest()
    {
        var result = Run(Request((CHALLENGE, CHALLENGE_TEXT.Replace("public import Sample.Basic\n", "") + "-- fake: plain\n")));

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.CRASHED));
            Assert.That(result.Refusal, Is.Empty, "a fault of the machine's, never a verdict on the challenge");
            Assert.That(result.Message, Does.Contain("module system's parts"));
            Assert.That(File.Exists(Path.Combine(m_folder, "challenge", ProofChallengeReplay.FILE)), Is.False, "nothing was exported");
        });
    }

    [Test]
    public void TheFilesOfAnEarlierRunAreNotReadAsThisOnesTest()
    {
        var stale = Path.Combine(m_folder, "challenge", ProofChallengeReplay.MODULE_FOLDER + "0", "Sample");
        Directory.CreateDirectory(stale);
        foreach (var part in ProofChallengeReplay.MODULE_SYSTEM_PARTS)
            File.WriteAllText(Path.Combine(stale, "Challenge" + part), "an earlier run's");

        var result = Run(Request((CHALLENGE, CHALLENGE_TEXT.Replace("public import Sample.Basic\n", "") + "-- fake: plain\n")));

        Assert.That(result.Execution, Is.EqualTo(ProofResultWords.CRASHED), "the parts left by an earlier run do not stand in for this one's");
    }

    [Test]
    public void TheExportersFolderIsEmptiedBeforeItRunsTest()
    {
        // The exporter's own folder is on its search path: a module left there by an earlier run could be read as this one's.
        var exported = Path.Combine(m_folder, "challenge", ProofChallengeReplay.EXPORT_FOLDER);
        var stale = Path.Combine(exported, "Sample", "Other.olean");
        Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
        File.WriteAllText(stale, "an earlier run's");

        var result = Run(Request((BASIC, BASIC_TEXT), (CHALLENGE, CHALLENGE_TEXT)));

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.COMPLETED), result.Message);
            Assert.That(File.Exists(stale), Is.False, "nothing of an earlier run stays on the exporter's search path");
            Assert.That(File.Exists(Path.Combine(exported, "fake_export_args.json")), Is.True, "the exporter ran in its folder");
        });
    }

    [Test]
    public void AModuleThatGivesAnErrorIsAChallengeErrorTest()
    {
        var result = Run(Request((BASIC, BASIC_TEXT), (CHALLENGE, CHALLENGE_TEXT + "-- fake: error\n")));

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.CHALLENGE_ERROR)));
            Assert.That(result.Message, Does.Contain("unknown identifier"));
        });
    }

    [TestCase("short", ProofResultWords.CRASHED, "", 2, TestName = "{m}(twice short of memory: no answer)")]
    [TestCase("shortonce", ProofResultWords.COMPLETED, "", 1, TestName = "{m}(once: the second run answers)")]
    [TestCase("quotes", ProofResultWords.COMPLETED, ProofResultWords.CHALLENGE_ERROR, 0, TestName = "{m}(the same words of a line of the challenge are the challenge's)")]
    public void AMachineShortOfMemoryForTheLibrarySaysNothingOfTheChallengeTest(string order, string execution, string refusal, int runs)
    {
        var result = Run(Request((CHALLENGE, CHALLENGE_TEXT.Replace("public import Sample.Basic\n", "") + $"-- fake: {order}\n")));

        var before = Path.Combine(m_folder, "challenge", "ran_before");
        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Refusal), Is.EqualTo((execution, refusal)), result.Message);
            Assert.That(File.Exists(before) ? File.ReadAllText(before).Length : 0, Is.EqualTo(runs), "the runs that could not read the library");
            if (order == "short")
                Assert.That(result.Message, Does.Contain("<profile>").And.Not.Contain(m_folder), "it says which file, and no folder of the machine");
        });
    }

    [Test]
    public void AMachineThatCannotHoldLeanIsTheNodesFaultTest()
    {
        var fault = Assert.Throws<ProofPackageException>(() => ProofChallengeReplay.Run(m_revision, Request((CHALLENGE, CHALLENGE_TEXT)),
            new ProofDegreeFake(ProofDegreeFake.Linux(cores: 8, total: 4, available: 3)).Admission(), CancellationToken.None))!;

        Assert.That(fault.Code, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
    }

    [TestCase("import Mathlib\n\ntheorem t : True := sorry\n", 1)]
    [TestCase("module\n\npublic import Mathlib\nimport Mathlib.Order /- here -/\n\ntheorem t : True := sorry\n", 4)]
    [TestCase("/- a\ncomment -/\n-- another\nimport Mathlib", 4)]
    [TestCase("theorem t : True := sorry\n", 1, TestName = "{m}(a file without an import)")]
    public void TheLinesOfAHeaderTest(string text, int lines)
    {
        Assert.That(ProofChallengeModules.HeaderLines(text), Is.EqualTo(lines));
    }

    [Test]
    public void AModuleThatImportsALaterOneDoesNotFindItTest()
    {
        var result = Run(Request((CHALLENGE, CHALLENGE_TEXT), (BASIC, BASIC_TEXT)));

        Assert.That((result.Execution, result.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.CHALLENGE_ERROR)), "a later module's folder is not on the search path");
    }

    #endregion

    #region Sandbox Tests

    [Test]
    public void OnLinuxEveryProgramStartsInTheSandboxBoundToWhatItReadsTest()
    {
        var request = Request((BASIC, BASIC_TEXT), (CHALLENGE, CHALLENGE_TEXT));
        request = Means(request, new ProofReplayMeans { Bwrap = "/usr/bin/bwrap", SystemdRun = "/usr/bin/systemd-run" });
        var first = Path.Combine(request.Folder, ProofChallengeReplay.MODULE_FOLDER + "0");
        var second = Path.Combine(request.Folder, ProofChallengeReplay.MODULE_FOLDER + "1");
        var exported = Path.Combine(request.Folder, ProofChallengeReplay.EXPORT_FOLDER);

        var elaboration = ProofChallengeReplay.Launch(m_revision, request, second, [first], Path.Combine("Sample", "Challenge"));
        var export = ProofChallengeExportRun.Launch(m_revision, request, [first, second], exported);
        if (!OperatingSystem.IsLinux())
        {
            Assert.That((elaboration.Sandbox, export.Sandbox), Is.EqualTo((ProofResultWords.NONE, ProofResultWords.NONE)), "Windows and macOS keep the process runner's caps");
            return;
        }

        Assert.Multiple(() =>
        {
            Bound(elaboration.Request.Arguments.ToList(), second, [m_revision.Root, m_revision.SearchPath[0], first], [second]);
            Bound(export.Request.Arguments.ToList(), exported, [m_revision.Root, m_revision.SearchPath[0], first, second], [exported]);
            Assert.That((elaboration.Sandbox, export.Sandbox), Is.EqualTo((ProofResultWords.BWRAP, ProofResultWords.BWRAP)));
            Assert.That(elaboration.Request.Program, Is.EqualTo("/usr/bin/systemd-run"), "inside the user's systemd scope");
        });
    }

    #endregion

    #region Tools

    private ProofChallengeReplayResult Run(ProofChallengeReplayRequest request)
    {
        // The stand-in of the exporter writes the sample export, which declares the theorem.
        var payload = Path.Combine(m_folder, "payload.ndjson");
        File.WriteAllBytes(payload, ProofExportSample.Base().Export.ToBytes());
        File.WriteAllText(Path.Combine(m_folder, ORDERS), JsonSerializer.Serialize(new Dictionary<string, object> { ["payload"] = payload, ["exit"] = 0 }));

        return ProofChallengeReplay.Run(m_revision, request, ProofDegreeFake.Roomy(), CancellationToken.None);
    }

    private ProofChallengeReplayRequest Request(params (string Name, string Text)[] modules)
    {
        return new ProofChallengeReplayRequest
        {
            Modules = [.. modules.Select(module => new ProofChallengeModuleData { Name = module.Name, Text = module.Text, Sha256 = ProofChallengeModules.Digest(module.Text) })],
            Theorems = [THEOREM],
            Policy = ProofConfirmPolicy.Of(["propext"], allowNative: false),
            Lean = ProofExportBuilder.LEAN,
            LeanGithash = ProofExportBuilder.GITHASH,
            Folder = Path.Combine(m_folder, "challenge"),
            WallCap = TimeSpan.FromMinutes(2),
            Elaborator = m_python,
            ElaboratorArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Challenge", "fake_lean.py")]
        };
    }

    private static ProofChallengeReplayRequest Means(ProofChallengeReplayRequest request, ProofReplayMeans means)
    {
        return new ProofChallengeReplayRequest
        {
            Modules = request.Modules, Theorems = request.Theorems, Policy = request.Policy, Lean = request.Lean, LeanGithash = request.LeanGithash, Folder = request.Folder,
            WallCap = request.WallCap, Means = means
        };
    }

    private static (List<string> Arguments, string Folder, List<string> Path) Ran(string folder)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(folder, "fake_lean.json")));
        var root = document.RootElement;
        return ([.. root.GetProperty("arguments").EnumerateArray().Select(item => item.GetString()!)], root.GetProperty("folder").GetString()!,
            [.. root.GetProperty("path").EnumerateArray().Select(item => item.GetString()!).Where(item => item.Length > 0)]);
    }

    /// <summary>
    /// Whether a program ran in the folder: by a file put there, since the folder a program reports is spelled through
    /// links resolved (macOS's temporary folder is a link).
    /// </summary>
    private static bool IsFolder(string ran, string folder)
    {
        var mark = Guid.NewGuid().ToString("N");
        File.WriteAllText(System.IO.Path.Combine(folder, mark), mark);
        try
        {
            return File.Exists(System.IO.Path.Combine(ran, mark));
        }
        finally
        {
            File.Delete(System.IO.Path.Combine(folder, mark));
        }
    }

    /// <summary>Holds the arguments of bubblewrap: what it binds read-only and what writable, before its own <c>--</c>.</summary>
    private static void Bound(List<string> arguments, string folder, IReadOnlyList<string> reads, IReadOnlyList<string> writes)
    {
        var start = arguments.IndexOf("--unshare-all");
        Assert.That(start, Is.GreaterThanOrEqualTo(0), "bubblewrap runs the program");
        var readOnly = new List<string>();
        var writable = new List<string>();
        for (var index = start; index < arguments.Count - 2 && arguments[index] != "--"; index++)
        {
            if (arguments[index] == "--ro-bind")
                readOnly.Add(arguments[index + 1]);
            else if (arguments[index] == "--bind")
                writable.Add(arguments[index + 1]);
        }

        Assert.That(readOnly, Is.SupersetOf(reads), "the toolchain, the library and the earlier modules, read-only");
        Assert.That(writable, Is.EqualTo(writes), $"only its own folder writable: {folder}");
    }

    #endregion
}
