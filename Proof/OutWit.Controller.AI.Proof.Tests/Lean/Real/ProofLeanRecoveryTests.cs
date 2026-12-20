using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// What Lean does with the constructs the language layer refuses because Lean does not always
/// read them as the text they look like: a string whose interpolation does not parse, a string
/// with an escape Lean does not have, a string left open, and a comment inside markup of a
/// namespace whose syntax reads characters itself. Each is shown with Lean: a command stands
/// behind it (an evaluation of a number no text holds elsewhere), and the test says whether Lean
/// ran it, printing every message Lean gave. The layer refuses each of them already: these tests
/// hold the reason, not the verdict. Beside them, the shapes of a proof body on the lines after the
/// challenge's head, as the assembler writes it: the honest ones are accepted, and a tactic block
/// on the first column is no block for Lean, as it would not be in a whole declaration either.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.FRESH)]
[NonParallelizable]
public sealed class ProofLeanRecoveryTests
{
    #region Constants

    private const string WITNESS = "314159";
    private const string HEADER = "import Mathlib\n";
    private const string CHALLENGE = "theorem wit_recovery : True := by sorry";

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_setup = ProofLeanData.WithPrelude(ProofLeanData.RequireProfile(), out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
    }

    #endregion

    #region Recovery Tests

    [Test]
    public void AnInterpolationThatDoesNotParseLetsTheCommandBehindItRunTest()
    {
        Hold("interpolation", $"def witCaseA : String := s!\"x {{ ( }} y\n#eval {WITNESS}\n\"\n", "  have h := s!\"x { ( } y\"\n  trivial", ran: true);
    }

    [Test]
    public void AnUnknownEscapeLetsTheCommandBehindItRunTest()
    {
        Hold("escape", $"def witCaseB : String := \"x \\q\n#eval {WITNESS}\n\"\n", "  have h := \"x \\q\"\n  trivial", ran: true);
    }

    [Test]
    public void AStringLeftOpenLetsTheCommandBehindItRunTest()
    {
        Hold("open string", $"def witCaseC : String := \"x\n#eval {WITNESS}\n", "  have h := \"x\n  trivial", ran: true);
    }

    [Test]
    public void ACommentInMarkupLetsTheCommandBehindItRunTest()
    {
        Hold("markup", $"open ProofWidgets.Jsx in\ndef witCaseD := <b>a -- b</b> #eval {WITNESS}\n", null, ran: true);

        Assert.That(ProofLangSanitizer.Open("ProofWidgets.Jsx").Refusal?.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED), "no item opens the namespace");
    }

    #endregion

    #region Body Tests

    [TestCase("by\n  simp")]
    [TestCase("rfl")]
    [TestCase("by\n  -- a comment first\n  simp")]
    public void ABodyOnTheLinesAfterTheHeadIsAcceptedTest(string body)
    {
        Assert.That(Body(body).Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
    }

    [Test]
    public void ATacticBlockOnTheFirstColumnIsNoBlockForLeanTest()
    {
        // Lean takes the tactics of a block only to the right of the column the command starts
        // at: the block is empty, and the tactic on the first column is no command.
        var result = Body("by\nsimp");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.UnsolvedGoals));
        });
    }

    #endregion

    #region Tools

    /// <summary>A body of the challenge <c>n + 0 = n</c>, assembled and run.</summary>
    private ProofCheckResult Body(string body)
    {
        var challenge = ProofLangSanitizer.Challenge("theorem wit_body (n : Nat) : n + 0 = n := by sorry").Value!;
        var solution = ProofLangSanitizer.Solution(challenge, body);
        Assert.That(solution.IsAccepted, Is.True, "the layer takes the body");

        var assembly = ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 }, solution.Value!);
        var result = ProofLeanRun.Check(m_setup, new ProofLeanItem
        {
            Folder = Path.Combine(ProofLeanData.Work(), "body"),
            Assembly = assembly,
            ImportLines = 2,
            HardCap = ProofLeanData.HardCap()
        }, admission: ProofLeanData.Admission());

        TestContext.Out.WriteLine(assembly.Text);
        TestContext.Out.WriteLine($"{ProofCheckWords.Of(result.Verdict)}, {ProofCheckWords.Of(result.Execution)}, {result.Cause}; first error: {result.FirstError.ReplaceLineEndings(" ")}");
        return result;
    }

    /// <summary>
    /// Runs a text through Lean, prints what Lean said, and holds whether the command behind the
    /// construct ran; holds that the layer refuses the construct in a solution.
    /// </summary>
    private void Hold(string name, string text, string? inSolution, bool ran)
    {
        if (inSolution != null)
        {
            var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
            var refused = ProofLangSanitizer.Solution(challenge, "theorem wit_recovery : True := by\n" + inSolution);
            Assert.That(refused.IsAccepted, Is.False, "the layer refuses the construct in a solution");
            TestContext.Out.WriteLine($"{name}: the layer refuses it with {refused.Refusal?.Code}: {refused.Refusal?.Reason}");
        }

        var folder = Path.Combine(ProofLeanData.Work(), "recovery");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "case.lean"), HEADER + text, new UTF8Encoding(false));
        var said = new ProofProcessLinesSink();
        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = m_setup.Lean,
            Arguments = ["--json", "-DElab.async=false", "case.lean"],
            Folder = folder,
            Environment = ProofLeanEnvironment.For(m_setup, folder, ""),
            WallCap = ProofLeanData.HardCap() + ProofLeanItem.GRACE
        }, said);

        var witnessed = false;
        TestContext.Out.WriteLine($"{name}: Lean ended {result.Ending}, exit {result.ExitCode}; it said:");
        foreach (var line in said.Lines)
        {
            try
            {
                using var message = JsonDocument.Parse(line);
                var data = message.RootElement.GetProperty("data").GetString() ?? "";
                var severity = message.RootElement.GetProperty("severity").GetString();
                var at = message.RootElement.GetProperty("pos");
                witnessed |= severity == "information" && data.Trim() == WITNESS;
                TestContext.Out.WriteLine($"  {severity} at {at.GetProperty("line").GetInt32()}:{at.GetProperty("column").GetInt32()}: {data.ReplaceLineEndings(" ")}");
            }
            catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                TestContext.Out.WriteLine("  (not a message) " + line);
            }
        }

        TestContext.Out.WriteLine($"{name}: the command behind it {(witnessed ? "ran" : "did not run")}");
        Assert.That(witnessed, Is.EqualTo(ran), $"whether Lean ran the command behind the {name}");
    }

    #endregion
}
