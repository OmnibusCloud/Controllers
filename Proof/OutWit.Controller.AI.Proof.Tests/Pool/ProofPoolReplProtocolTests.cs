using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofLeanFixtures;

namespace OutWit.Controller.AI.Proof.Tests.Pool;

/// <summary>
/// The forms of the read-eval-print loop, held without Lean: an item's text cut into its import
/// lines and the rest; a command is one line of JSON whose text is the item's, byte for byte, with
/// a character beyond the basic plane unescaped; and the loop's answers, as the loop writes them
/// (the committed fixtures), mapped into Lean's own words and places, so that the fresh path's
/// reader finds the report at its place and the classifier gives the verdict. Every other shape
/// of an answer or of a message is unreadable, and nothing makes the reader throw.
/// </summary>
[TestFixture]
public sealed class ProofPoolReplProtocolTests
{
    #region Text Tests

    [Test]
    public void TheHeaderAndTheBodyMakeTheItemsTextTest()
    {
        var item = Item();

        Assert.Multiple(() =>
        {
            Assert.That(ProofPoolReplProtocol.Header(item) + ProofPoolReplProtocol.Body(item), Is.EqualTo(item.Assembly.Text));
            Assert.That(ProofPoolReplProtocol.Header(item), Is.EqualTo("import Mathlib\nimport WitProof\n"));
            Assert.That(ProofPoolReplProtocol.Body(item), Does.StartWith("set_option maxHeartbeats "));
            Assert.That(ProofPoolReplProtocol.Body(item).Split('\n'), Has.None.StartsWith("import "));
        });
    }

    [Test]
    public void ACommandIsOneLineOfJsonThatHoldsTheTextTest()
    {
        var body = ProofPoolReplProtocol.Body(Item());
        var command = ProofPoolReplProtocol.Command(body, 7);

        using var document = JsonDocument.Parse(command);
        Assert.Multiple(() =>
        {
            Assert.That(command, Does.Not.Contain("\n").And.Not.Contain("\r"));
            Assert.That(document.RootElement.GetProperty("cmd").GetString(), Is.EqualTo(body));
            Assert.That(document.RootElement.GetProperty("env").GetInt32(), Is.EqualTo(7));
        });
    }

    [Test]
    public void AnImportNamesNoEnvironmentTest()
    {
        using var document = JsonDocument.Parse(ProofPoolReplProtocol.Import("import Mathlib\nimport WitProof\n"));

        Assert.Multiple(() =>
        {
            Assert.That(document.RootElement.GetProperty("cmd").GetString(), Is.EqualTo("import Mathlib\nimport WitProof\n"));
            Assert.That(document.RootElement.TryGetProperty("env", out _), Is.False);
        });
    }

    [Test]
    public void ACharacterBeyondTheBasicPlaneGoesUnescapedTest()
    {
        // U+1D4DD, Mathlib's script N of neighbourhoods: two UTF-16 halves in .NET, one character to Lean.
        var script = new string(new[] { (char)0xD835, (char)0xDCDD });
        var command = ProofPoolReplProtocol.Command("theorem t : " + script + " = " + script, 0);
        var bytes = Encoding.UTF8.GetBytes(command);

        Assert.Multiple(() =>
        {
            Assert.That(command, Does.Contain(script));
            Assert.That(command, Does.Not.Contain("\\u"));
            Assert.That(Convert.ToHexString(bytes), Does.Contain("F09D939D"));
            Assert.That(JsonDocument.Parse(command).RootElement.GetProperty("cmd").GetString(), Is.EqualTo("theorem t : " + script + " = " + script));
        });
    }

    [Test]
    public void QuotesBackslashesAndControlCharactersAreEscapedTest()
    {
        var text = "a \"b\" \\c\td\re" + (char)1 + "f\n";
        var command = ProofPoolReplProtocol.Command(text, 0);

        Assert.Multiple(() =>
        {
            Assert.That(command, Does.Contain("\\\"b\\\"").And.Contain("\\\\c").And.Contain("\\t").And.Contain("\\r").And.Contain("\\u0001").And.Contain("\\n"));
            Assert.That(JsonDocument.Parse(command).RootElement.GetProperty("cmd").GetString(), Is.EqualTo(text));
        });
    }

    #endregion

    #region Fixture Tests

    [Test]
    public void TheImportsAnswerNamesItsEnvironmentTest()
    {
        var output = new ProofLeanOutput(0);
        var answer = ProofPoolReplProtocol.Read(ProofPoolFixtures.Answer(ProofPoolFixtures.IMPORT), 0, output);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Kind, Is.EqualTo(ProofPoolReplKind.Answer));
            Assert.That(answer.Env, Is.Zero);
            Assert.That(output.Errors + output.Unreadable, Is.Zero);
        });
    }

    [Test]
    public void AnAcceptedItemsAnswerIsReadAsLeansOwnTest()
    {
        var item = Item();
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        var answer = ProofPoolReplProtocol.Read(ProofPoolFixtures.Answer(ProofPoolFixtures.ACCEPTED), item.ImportLines, output);
        var result = ProofCheckClassifier.ClassifyAnswer(item, Cost(), output, NONCE);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Kind, Is.EqualTo(ProofPoolReplKind.Answer));
            Assert.That(answer.Env, Is.EqualTo(1));
            Assert.That(output.Unreadable, Is.Zero);
            Assert.That(output.Warnings, Is.EqualTo(1));
            Assert.That(output.Candidates, Is.EqualTo(1), "the report stands at its place in the item's text");
            Assert.That(ProofLeanReport.Parse(output.ReportTexts[0])!.Nonce, Is.EqualTo(NONCE));
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Completed));
            Assert.That(result.ExitCode, Is.Null, "a pooled process gives no exit code for an item");
        });
    }

    [Test]
    public void ARejectedItemsErrorIsPlacedInTheSolutionTest()
    {
        var item = ProofPoolFixtures.Rejected();
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        ProofPoolReplProtocol.Read(ProofPoolFixtures.Answer(ProofPoolFixtures.REJECTED), item.ImportLines, output);
        var result = ProofCheckClassifier.ClassifyAnswer(item, Cost(), output, NONCE);

        Assert.Multiple(() =>
        {
            Assert.That(output.Errors, Is.EqualTo(1));
            Assert.That(output.ErrorMessages[0].Line, Is.EqualTo(ProofPoolFixtures.BODY_LAST_LINE), "the import lines are added");
            Assert.That(ProofCheckClassifier.Place(item, output.ErrorMessages[0].Line), Is.EqualTo(ProofCheckPart.Solution));
            Assert.That(output.ErrorMessages[0].EndLine, Is.EqualTo(ProofPoolFixtures.BODY_LAST_LINE));
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.TypeMismatch));
        });
    }

    [Test]
    public void TheLoopsOwnErrorIsRefusedTest()
    {
        var answer = ProofPoolReplProtocol.Read(ProofPoolFixtures.Answer(ProofPoolFixtures.REFUSED), 2, new ProofLeanOutput(13));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Kind, Is.EqualTo(ProofPoolReplKind.Refused));
            Assert.That(answer.Said, Is.EqualTo("Unknown environment."));
        });
    }

    [Test]
    public void AReportWithAnotherNonceIsNoReportTest()
    {
        var item = Item();
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        ProofPoolReplProtocol.Read(ProofPoolFixtures.Answer(ProofPoolFixtures.ACCEPTED), item.ImportLines, output);

        var result = ProofCheckClassifier.ClassifyAnswer(item, Cost(), output, "another");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Undetermined));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ReportInvalid));
        });
    }

    #endregion

    #region Severity Tests

    [TestCase("info", "information")]
    [TestCase("trace", "information")]
    [TestCase("warning", "warning")]
    [TestCase("error", "error")]
    [TestCase("information", "information")]
    [TestCase("fatal", "fatal")]
    public void TheLoopsSeveritiesAreLeansTest(string word, string lean)
    {
        Assert.That(ProofPoolReplProtocol.Severity(word), Is.EqualTo(lean));
    }

    #endregion

    #region Refusal Tests

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("this is no answer")]
    [TestCase("[1, 2]")]
    [TestCase("{\"env\": -1}")]
    [TestCase("{\"env\": 1.5}")]
    [TestCase("{\"env\": \"1\"}")]
    [TestCase("{\"env\": 1, \"messages\": {}}")]
    [TestCase("{\"message\": 3}")]
    [TestCase("{\"other\": 1}")]
    [TestCase("{\"env\": 1")]
    public void AnAnswerOfAnotherShapeIsUnreadableTest(string text)
    {
        Assert.That(ProofPoolReplProtocol.Read(text, 2, new ProofLeanOutput(13)).Kind, Is.EqualTo(ProofPoolReplKind.Unreadable));
    }

    [TestCase("{\"severity\": \"fatal\", \"pos\": {\"line\": 1, \"column\": 0}, \"data\": \"x\"}")]
    [TestCase("{\"severity\": \"info\", \"pos\": {\"line\": 0, \"column\": 0}, \"data\": \"x\"}")]
    [TestCase("{\"severity\": \"info\", \"pos\": {\"line\": 1, \"column\": -1}, \"data\": \"x\"}")]
    [TestCase("{\"severity\": \"info\", \"pos\": {\"line\": 1}, \"data\": \"x\"}")]
    [TestCase("{\"severity\": \"info\", \"data\": \"x\"}")]
    [TestCase("{\"severity\": \"info\", \"pos\": {\"line\": 1, \"column\": 0}}")]
    [TestCase("{\"severity\": 1, \"pos\": {\"line\": 1, \"column\": 0}, \"data\": \"x\"}")]
    [TestCase("\"a message\"")]
    public void AMessageOfAnotherShapeIsUnreadableTest(string message)
    {
        var item = Item();
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        var answer = ProofPoolReplProtocol.Read("{\"env\": 1, \"messages\": [" + message + "]}", item.ImportLines, output);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Kind, Is.EqualTo(ProofPoolReplKind.Answer));
            Assert.That(output.Unreadable, Is.EqualTo(1));
            Assert.That(ProofCheckClassifier.ClassifyAnswer(item, Cost(), output, NONCE).Cause, Is.EqualTo(ProofCheckCause.OutputUnreadable));
        });
    }

    [Test]
    public void ADeepAnswerIsUnreadableTest()
    {
        var deep = new string('[', 64) + new string(']', 64);

        Assert.That(ProofPoolReplProtocol.Read("{\"env\": 1, \"infotree\": " + deep + "}", 2, new ProofLeanOutput(13)).Kind, Is.EqualTo(ProofPoolReplKind.Unreadable));
    }

    #endregion

    #region Tools

    private static ProofProcessResult Cost()
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, Seconds = 0.5, PeakMemory = 1L << 20 };
    }

    #endregion
}
