using System.Text;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Pool;

/// <summary>
/// What a pooled process writes, cut into answers: an answer over several lines ends at a blank
/// line, answers follow each other, blank lines between them are skipped, an answer past the
/// bound or with a line too long to read is handed on spoiled, never held, and a last answer
/// without its blank line is never handed on. The bytes come as the process writes them, in
/// pieces of any size.
/// </summary>
[TestFixture]
public sealed class ProofPoolReplAnswersTests
{
    #region Tests

    [Test]
    public void AnAnswerOverSeveralLinesEndsAtABlankLineTest()
    {
        var answers = Read(ProofPoolFixtures.Answer(ProofPoolFixtures.ACCEPTED) + "\n");

        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.Count.EqualTo(1));
            Assert.That(answers[0], Is.EqualTo(ProofPoolFixtures.Answer(ProofPoolFixtures.ACCEPTED)));
        });
    }

    [Test]
    public void AnswersFollowEachOtherAndBlankLinesBetweenAreSkippedTest()
    {
        var answers = Read("\n\n{\"env\": 0}\n\n\r\n{\"env\":\n 1}\r\n\r\n{\"env\": 2}\n");

        Assert.That(answers, Is.EqualTo(new[] { "{\"env\": 0}\n", "{\"env\":\n 1}\n" }), "the third has no blank line behind it yet");
    }

    [Test]
    public void ALineTooLongSpoilsItsAnswerOnlyTest()
    {
        var sink = new ProofPoolReplAnswers();
        var lines = new ProofProcessLines(sink, 64, long.MaxValue);
        lines.Take(Encoding.UTF8.GetBytes("{\"env\": 0, \"messages\": [\n" + new string('x', 200) + "\n]}\n\n{\"env\": 1}\n\n"));

        Assert.Multiple(() =>
        {
            Assert.That(sink.TryTake(TimeSpan.Zero, out var first), Is.True);
            Assert.That(first, Is.Empty, "spoiled");
            Assert.That(sink.TryTake(TimeSpan.Zero, out var second), Is.True);
            Assert.That(second, Is.EqualTo("{\"env\": 1}\n"));
        });
    }

    [Test]
    public void AnAnswerPastTheBoundIsSpoiledAndNotHeldTest()
    {
        var sink = new ProofPoolReplAnswers();
        var line = new string('x', 1 << 20);
        for (var index = 0; index <= ProofPoolReplAnswers.ANSWER_CAP / line.Length; index++)
            sink.Line(line);

        sink.Line("");

        Assert.Multiple(() =>
        {
            Assert.That(sink.TryTake(TimeSpan.Zero, out var answer), Is.True);
            Assert.That(answer, Is.Empty);
        });
    }

    [Test]
    public void NothingComesWhenNothingWasWrittenTest()
    {
        Assert.That(new ProofPoolReplAnswers().TryTake(TimeSpan.FromMilliseconds(10), out _), Is.False);
    }

    #endregion

    #region Tools

    /// <summary>The answers of a text written in pieces of three bytes, as a pipe may hand them on.</summary>
    private static List<string> Read(string text)
    {
        var sink = new ProofPoolReplAnswers();
        var lines = new ProofProcessLines(sink, ProofProcessRequest.DEFAULT_LINE_CAP, long.MaxValue);
        var bytes = Encoding.UTF8.GetBytes(text);
        for (var at = 0; at < bytes.Length; at += 3)
            lines.Take(bytes.AsSpan(at, Math.Min(3, bytes.Length - at)));

        var answers = new List<string>();
        while (sink.TryTake(TimeSpan.Zero, out var answer))
            answers.Add(answer);

        return answers;
    }

    #endregion
}
