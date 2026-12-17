using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The read-eval-print loop itself, built against the profile's toolchain: its answers to the
/// fixed commands are those the committed fixtures hold (but for the heartbeats and nanoseconds,
/// which no two runs share), and they read as Lean's own; and items in one pooled process do
/// not see each other: an item that declares a name leaves nothing the next item's text can
/// use, and the same declaration is taken again. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.POOL)]
[NonParallelizable]
public sealed class ProofPoolReplRealTests
{
    #region Constants

    private static readonly TimeSpan WAIT = TimeSpan.FromMinutes(10);

    /// <summary>The counts that differ from run to run, inside the report's text.</summary>
    private static readonly Regex VARIABLE = new(@"(?<=\\""(?:heartbeats|nanos)\\"":)\d+", RegexOptions.CultureInvariant);

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var setup = ProofLeanData.WithPrelude(ProofLeanData.RequireProfile(), out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
        m_setup = ProofLeanData.RequireRepl(setup);
    }

    #endregion

    #region Fixture Tests

    [Test]
    public void TheLoopAnswersAsTheFixturesSayTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "repl-fixtures");
        Directory.CreateDirectory(folder);
        var nonceFile = Path.Combine(folder, ProofPoolRepl.NONCE_FILE);
        File.WriteAllText(nonceFile, ProofLeanFixtures.NONCE, new UTF8Encoding(false));
        var accepted = ProofLeanFixtures.Item();
        var rejected = ProofPoolFixtures.Rejected();

        var live = new Dictionary<string, string>(StringComparer.Ordinal);
        using (var tree = ProofProcessTree.Start(new ProofProcessRequest
        {
            Program = m_setup.Repl,
            Folder = folder,
            Environment = ProofLeanEnvironment.ForPool(m_setup, folder, nonceFile),
            WallCap = WAIT,
            Input = true
        }))
        {
            var answers = new ProofPoolReplAnswers();
            var lines = new ProofProcessLines(answers, ProofProcessRequest.DEFAULT_LINE_CAP, long.MaxValue);
            _ = Task.Factory.StartNew(() => lines.Pump(tree.Output), TaskCreationOptions.LongRunning);

            live[ProofPoolFixtures.IMPORT] = Ask(tree, answers, ProofPoolReplProtocol.Import(ProofPoolReplProtocol.Header(accepted)));
            live[ProofPoolFixtures.ACCEPTED] = Ask(tree, answers, ProofPoolReplProtocol.Command(ProofPoolReplProtocol.Body(accepted), 0));
            live[ProofPoolFixtures.REJECTED] = Ask(tree, answers, ProofPoolReplProtocol.Command(ProofPoolReplProtocol.Body(rejected), 0));
            live[ProofPoolFixtures.SHOWN] = Ask(tree, answers, ProofPoolReplProtocol.Command(ProofLeanProbe.Question(), 0));
            live[ProofPoolFixtures.REFUSED] = Ask(tree, answers, ProofPoolReplProtocol.Command(ProofPoolReplProtocol.Body(accepted), ProofPoolFixtures.MISSING_ENV));
            tree.Kill();
        }

        var keep = Environment.GetEnvironmentVariable(ProofLeanData.ANSWERS_VARIABLE);
        foreach (var (name, text) in live)
        {
            TestContext.Out.WriteLine($"--- {name}\n{text}");
            if (!string.IsNullOrEmpty(keep))
            {
                Directory.CreateDirectory(keep);
                File.WriteAllText(Path.Combine(keep, name), text, new UTF8Encoding(false));
            }
        }

        Assert.Multiple(() =>
        {
            foreach (var (name, text) in live)
                Assert.That(Masked(text), Is.EqualTo(Masked(ProofPoolFixtures.Answer(name))), $"the loop's answer {name} is the fixture's");

            Assert.That(Classify(accepted, live[ProofPoolFixtures.ACCEPTED]).Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(Classify(rejected, live[ProofPoolFixtures.REJECTED]).Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
        });
    }

    #endregion

    #region Isolation Tests

    [Test]
    public void AnItemSeesNothingAnEarlierItemDeclaredTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "repl-isolation");
        var declares = Item("wit_pool_probe_one", "theorem wit_pool_probe_one : (2 : Nat) + 2 = 4 := by norm_num", folder);
        var uses = Item("wit_pool_probe_two", "theorem wit_pool_probe_two : (2 : Nat) + 2 = 4 := wit_pool_probe_one", folder);
        var again = Item("wit_pool_probe_one", "theorem wit_pool_probe_one : (2 : Nat) + 2 = 4 := by norm_num", folder);

        var run = ProofPool.Run(m_setup, [declares, uses, again], new ProofPoolOptions { Degree = 1, Folder = Path.Combine(folder, "processes") });
        TestContext.Out.WriteLine(run.Stats.Describe());
        foreach (var row in run.Rows)
            TestContext.Out.WriteLine($"{row.Index}: {row.Path}, {row.Ending}, {ProofCheckWords.Of(row.Result.Verdict)}, {row.Result.Cause}, heartbeats {row.Result.SolutionHeartbeats}; {row.Result.FirstError.ReplaceLineEndings(" ")}");

        Assert.Multiple(() =>
        {
            Assert.That(run.Stats.Processes, Is.EqualTo(1), "one process took the three items");
            Assert.That(run.Rows.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Pool));
            Assert.That(run.Rows[0].Result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(run.Rows[0].Result.SolutionHeartbeats, Is.GreaterThan(0), "the measures were made under the item's own nonce");
            Assert.That(run.Rows[1].Result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected), "the name the first item declared is not there");
            Assert.That(run.Rows[1].Result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.UnknownIdentifier));
            Assert.That(run.Rows[2].Result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted), "the same declaration is taken again");
        });
    }

    #endregion

    #region Path Tests

    [Test]
    public void AnItemWithMoreErrorsThanLeansOwnLimitGetsOneAnswerOnBothPathsTest()
    {
        // Lean ends a file at its 101st error by default, the loop never does: two honest machines, one on each path, gave
        // different axioms for such an item, and one of them was counted a liar. Each line fails for itself: decide looks at
        // no hypothesis, so what an earlier line claims (an error leaves its claim standing) proves none of the later ones.
        const int LINES = 150;
        var folder = Path.Combine(ProofLeanData.Work(), "repl-many-errors");
        var lines = Enumerable.Range(1, LINES).Select(at => $"  have h{at} : ({at} : Nat) = 0 := by decide");
        var text = "theorem wit_pool_probe_many : (2 : Nat) + 2 = 4 := by\n" + string.Join('\n', lines) + "\n  norm_num";

        var run = ProofPool.Run(m_setup, [Item("wit_pool_probe_many", text, Path.Combine(folder, "pool"))], new ProofPoolOptions { Degree = 1, Folder = Path.Combine(folder, "processes") });
        var pooled = run.Rows[0].Result;
        var fresh = ProofLeanRun.Check(m_setup, Item("wit_pool_probe_many", text, Path.Combine(folder, "fresh")));
        foreach (var (path, result) in new[] { ("pool", pooled), ("fresh", fresh) })
            TestContext.Out.WriteLine($"{path}: {ProofCheckWords.Of(result.Verdict)}, {ProofCheckWords.Of(result.Execution)}, {result.Cause}, {result.SolutionErrors} errors, axioms {string.Join(' ', result.Axioms)}; {result.FirstError.ReplaceLineEndings(" ")}");

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Path, Is.EqualTo(ProofPoolPath.Pool));
            Assert.That(pooled.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(pooled.SolutionErrors, Is.GreaterThan(100), "more than Lean's own limit");
            Assert.That(fresh.Verdict, Is.EqualTo(pooled.Verdict));
            Assert.That(fresh.SolutionErrors, Is.EqualTo(pooled.SolutionErrors));
            Assert.That(fresh.Axioms, Is.EqualTo(pooled.Axioms), "what two answers are compared by");
            Assert.That(fresh.Axioms, Does.Contain("sorryAx"), "the report came");
        });
    }

    #endregion

    #region Tools

    private static string Ask(ProofProcessTree tree, ProofPoolReplAnswers answers, string command)
    {
        tree.Input!.Write(Encoding.UTF8.GetBytes(command + "\n\n"));
        tree.Input.Flush();
        Assert.That(answers.TryTake(WAIT, out var answer), Is.True, "the loop answers: " + command[..Math.Min(80, command.Length)]);
        return answer;
    }

    private static ProofCheckResult Classify(ProofLeanItem item, string answer)
    {
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        ProofPoolReplProtocol.Read(answer, item.ImportLines, output);
        return ProofCheckClassifier.ClassifyAnswer(item, new ProofProcessResult { Ending = ProofProcessEnding.Exited }, output, ProofLeanFixtures.NONCE);
    }

    private static string Masked(string text)
    {
        return VARIABLE.Replace(text, "#");
    }

    private static ProofLeanItem Item(string name, string solutionText, string folder)
    {
        var challenge = ProofLangSanitizer.Challenge($"theorem {name} : (2 : Nat) + 2 = 4 := by sorry");
        Assert.That(challenge.IsAccepted, Is.True, "the challenge passes the layer");
        var solution = ProofLangSanitizer.Solution(challenge.Value!, solutionText);
        Assert.That(solution.IsAccepted, Is.True, "the solution passes the layer");

        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        return new ProofLeanItem
        {
            Folder = Path.Combine(folder, name),
            Assembly = ProofLangAssembler.Assemble(header, solution.Value!),
            ImportLines = 2,
            HardCap = ProofLeanData.HardCap()
        };
    }

    #endregion
}
