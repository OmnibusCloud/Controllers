using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The import of the profile with Lean itself, on every platform, by one small module of Mathlib. The read-eval-print
/// loop does not say that an import failed: the answer is the one of an import that did not, and an item run there
/// reads as one whose challenge does not elaborate. So a process is asked for what the import gives, and the pool
/// takes none that does not show it. And an item in a fresh process has its own cap, from the moment Lean says that
/// the import has ended: the moment is seen through the pipe Lean writes to.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofProfileReal.SMALL)]
[NonParallelizable]
public sealed class ProofProfileImportRealTests
{
    #region Constants

    /// <summary>A module of the controller whose compiled file holds no more than the beginning of its header.</summary>
    private const string CUT = "cut short";

    /// <summary>A module of the controller that is in no folder of the search path.</summary>
    private const string MISSING = "missing";

    /// <summary>The bytes left of a compiled file cut short: the header of one is longer.</summary>
    private const int CUT_BYTES = 16;

    private const string CHALLENGE = "theorem small (p q : Prop) (h : p \u2227 q) : q \u2227 p := by sorry";
    private const string RIGHT = "by exact and_comm.mp h";
    private const string WRONG = "by exact h";

    /// <summary>A search that does not end in any test's time, run by compiled code, which no budget of heartbeats holds.</summary>
    private const string ENDLESS = "theorem endless : Nat.repeat (fun x => (x * 3 + 1) % 1000003) 30000000000 1 = 0 := by ";

    private static readonly TimeSpan WAIT = TimeSpan.FromMinutes(10);

    #endregion

    #region Fields

    private ProofProfileAnswer m_answer = null!;
    private ProofLeanSetup m_setup = null!;
    private ProofDegreeAdmission m_admission = null!;
    private string m_work = "";

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_answer = ProofProfileReal.Require();
        m_setup = m_answer.Setup!;
        m_work = Path.Combine(ProofLeanData.Work(), "imports");

        // One small module is imported: the machine need not hold the profile for it.
        m_admission = ProofDegreeFake.Roomy();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_answer?.Dispose();
    }

    #endregion

    #region Loop Tests

    [TestCase(CUT)]
    [TestCase(MISSING)]
    public void TheLoopAnswersAnImportThatFailedAsOneThatDidNotTest(string how)
    {
        var item = Item("small", CHALLENGE, RIGHT);

        var good = Ask(m_setup, item, "good");
        var broken = Ask(Broken(how), item, how.Replace(' ', '-'));
        foreach (var (name, answers) in new[] { ("a whole profile", good), ($"a module {how}", broken) })
            TestContext.Out.WriteLine($"=== {name}\n--- the import\n{answers.Import}--- the question\n{answers.Question}--- the item\n{answers.Item}");

        Assert.Multiple(() =>
        {
            Assert.That(broken.Import.Trim(), Is.EqualTo("{\"env\": 0}"), "the loop says nothing of the failure");
            Assert.That(broken.Import, Is.EqualTo(good.Import), "and answers as for a good import");
            Assert.That(Verdict(item, good.Item), Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(Verdict(item, broken.Item), Is.EqualTo(ProofCheckVerdict.ChallengeError), "an honest item reads as one whose challenge does not elaborate");
            Assert.That(IsShown(good.Question), Is.True, "the question tells the two apart");
            Assert.That(IsShown(broken.Question), Is.False);
            Assert.That(broken.Question, Is.EqualTo(ProofPoolFixtures.Answer(ProofPoolFixtures.NOT_SHOWN)), "the committed answer is the loop's");
        });
    }

    [TestCase(CUT)]
    [TestCase(MISSING)]
    public void ThePoolTakesNoProcessThatDidNotImportTest(string how)
    {
        var items = new[] { Item("small_right", CHALLENGE, RIGHT), Item("small_wrong", CHALLENGE, WRONG), Item("small_again", CHALLENGE, RIGHT) };

        // Every pooled process of the run fails its import; the fresh path has the whole profile.
        var run = ProofPool.Run(Broken(how), items, new ProofPoolOptions
        {
            Degree = 1,
            Folder = Path.Combine(m_work, "pool"),
            Admission = m_admission,
            Fresh = (item, token) => ProofLeanRun.Check(m_setup, item, token, admission: m_admission)
        });

        TestContext.Out.WriteLine(run.Stats.Describe());
        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Result.Verdict), Is.EqualTo(new[] { ProofCheckVerdict.Accepted, ProofCheckVerdict.Rejected, ProofCheckVerdict.Accepted }));
            Assert.That(run.Rows.Select(row => (row.Path, row.Ending)), Is.All.EqualTo((ProofPoolPath.Fresh, ProofPoolEnding.NotImported)));
            Assert.That(run.Stats.ImportsFailed, Is.EqualTo(ProofPoolOptions.DEFAULT_IMPORT_ATTEMPTS));
        });
    }

    #endregion

    #region Cap Tests

    [Test]
    public void AnItemThatNeverEndsIsEndedByItsOwnCapAfterTheImportTest()
    {
        var item = Item("endless", ENDLESS + "sorry", ENDLESS + "native_decide", TimeSpan.FromSeconds(5));

        var result = ProofLeanRun.Check(m_setup, item, admission: m_admission);

        TestContext.Out.WriteLine($"{ProofCheckWords.Of(result.Execution)}, {result.Cause} in {result.Seconds:F1} s: the import took {result.Seconds - item.WallCap.TotalSeconds:F1} s");
        Assert.Multiple(() =>
        {
            Assert.That((result.Verdict, result.Execution, result.Cause), Is.EqualTo((ProofCheckVerdict.Undetermined, ProofCheckExecution.Timeout, ProofCheckCause.None)),
                "Lean's sign came through the pipe when the import ended");
            Assert.That(result.Seconds, Is.LessThan(item.ImportCap.TotalSeconds));
        });
    }

    [Test]
    public void AnImportThatPassesItsCapIsNoTimeoutOfTheItemTest()
    {
        var item = Item("small", CHALLENGE, RIGHT, importCap: TimeSpan.FromMilliseconds(50));

        var result = ProofLeanRun.Check(m_setup, item, admission: m_admission);

        Assert.That((result.Verdict, result.Cause), Is.EqualTo((ProofCheckVerdict.Undetermined, ProofCheckCause.ProfileNotLoaded)));
    }

    #endregion

    #region Tools

    private ProofLeanItem Item(string name, string challengeText, string solutionText, TimeSpan? hardCap = null, TimeSpan? importCap = null)
    {
        var challenge = ProofLangSanitizer.Challenge(challengeText).Value!;
        var solution = ProofLangSanitizer.Solution(challenge, solutionText);
        Assert.That(solution.IsAccepted, Is.True, "the solution passes the layer");
        var header = new ProofLangHeader { Imports = ["Mathlib.Logic.Relator"], MaxHeartbeats = 200_000 };
        return new ProofLeanItem
        {
            Folder = Path.Combine(m_work, name),
            Assembly = ProofLangAssembler.Assemble(header, solution.Value!),
            ImportLines = header.Imports.Count + 1,
            HardCap = hardCap ?? TimeSpan.FromMinutes(5),
            ImportCap = importCap ?? ProofPoolOptions.DEFAULT_IMPORT_CAP
        };
    }

    /// <summary>The profile with the controller's module cut short, or without it: the last folder of the search path holds it.</summary>
    private ProofLeanSetup Broken(string how)
    {
        var folder = Path.Combine(m_work, "broken", how.Replace(' ', '-'));
        Directory.CreateDirectory(folder);
        if (how == CUT)
        {
            var name = ProofLangPrelude.MODULE + ".olean";
            File.WriteAllBytes(Path.Combine(folder, name), File.ReadAllBytes(Path.Combine(m_setup.SearchPath[^1], name))[..CUT_BYTES]);
        }

        return new ProofLeanSetup { Root = m_setup.Root, SearchPath = [.. m_setup.SearchPath.SkipLast(1), folder], Profile = m_setup.Profile, Repl = m_setup.Repl };
    }

    /// <summary>What the loop answers, as it writes it, to the import of an item's header, to the pool's question, and to the item.</summary>
    private (string Import, string Question, string Item) Ask(ProofLeanSetup setup, ProofLeanItem item, string name)
    {
        var folder = Path.Combine(m_work, "loop-" + name);
        Directory.CreateDirectory(folder);
        var nonceFile = Path.Combine(folder, ProofPoolRepl.NONCE_FILE);
        File.WriteAllText(nonceFile, ProofLeanFixtures.NONCE, new UTF8Encoding(false));
        using var tree = ProofProcessTree.Start(new ProofProcessRequest
        {
            Program = setup.Repl,
            Folder = folder,
            Environment = ProofLeanEnvironment.ForPool(setup, folder, nonceFile),
            WallCap = WAIT,
            Input = true
        });
        var answers = new ProofPoolReplAnswers();
        var lines = new ProofProcessLines(answers, ProofProcessRequest.DEFAULT_LINE_CAP, long.MaxValue);
        var reading = Task.Factory.StartNew(() => lines.Pump(tree.Output), TaskCreationOptions.LongRunning);

        string Answer(string command)
        {
            tree.Input!.Write(Encoding.UTF8.GetBytes(command + "\n\n"));
            tree.Input.Flush();
            Assert.That(answers.TryTake(WAIT, out var answer), Is.True, "the loop answers");
            return answer;
        }

        var said = (Answer(ProofPoolReplProtocol.Import(ProofPoolReplProtocol.Header(item))), Answer(ProofPoolReplProtocol.Command(ProofLeanProbe.Question(), 0)),
            Answer(ProofPoolReplProtocol.Command(ProofPoolReplProtocol.Body(item), 0)));
        tree.Kill();
        reading.Wait(TimeSpan.FromSeconds(10));
        return said;
    }

    private static bool IsShown(string answer)
    {
        var output = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE);
        ProofPoolReplProtocol.Read(answer, 0, output);
        return ProofLeanProbe.IsShown(output, ProofLeanFixtures.NONCE);
    }

    private static ProofCheckVerdict Verdict(ProofLeanItem item, string answer)
    {
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        ProofPoolReplProtocol.Read(answer, item.ImportLines, output);
        return ProofCheckClassifier.ClassifyAnswer(item, new ProofProcessResult { Ending = ProofProcessEnding.Exited }, output, ProofLeanFixtures.NONCE).Verdict;
    }

    #endregion
}
