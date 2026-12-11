using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using static OutWit.Controller.AI.Vision.Tests.Settlement.VisionSettleCases;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>
/// The rounds taken together, on answers alone: which chunks go out again in the repair round (Smt's rule: a chunk
/// without an answer, and a sampled one short of two), which go to the dispute round, and why a chunk was repaired.
/// </summary>
[TestFixture]
public sealed class VisionSettlementRoundsTests
{
    #region Repair Tests

    [Test]
    public void AChunkWithoutAnAnswerAndASampledOneShortOfTwoAreRepairedTest()
    {
        // 0: two answers; 1: one answer, two results back (sampled, one refused); 2: one answer, one result (not known
        // to be sampled); 3: a node's fault only.
        var main = Round(VisionRunWords.MAIN, 4);
        Take(main, 0, Copy(A), Copy(A));
        Take(main, 1, Copy(A));
        Refuse(main, 1, VisionRunWords.CONTENT);
        Take(main, 2, Copy(A));
        Fault(main, 3);

        Assert.Multiple(() =>
        {
            Assert.That(VisionSettlement.Sampled(main, 0.05), Is.EquivalentTo(new[] { 0, 1 }), "two results or more came back");
            Assert.That(VisionSettlement.Repairs(main, 0.05), Is.EqualTo(new[] { 1, 3 }));
            Assert.That(VisionSettlement.Repairs(main, 1), Is.EqualTo(new[] { 1, 2, 3 }), "a rate that asks for every chunk tells the host each was sampled");
            Assert.That(main.Fate(3), Is.EqualTo(VisionRunWords.NODE_FAULT));
        });
    }

    [Test]
    public void AChunkIsRepairedForItsReasonTest()
    {
        var main = Round(VisionRunWords.MAIN, 4);
        Take(main, 0, Copy(A));
        main.Returned[0] = 2;
        Fault(main, 1);
        Refuse(main, 2, VisionRunWords.UNREADABLE);

        Assert.Multiple(() =>
        {
            Assert.That(main.Fate(1), Is.EqualTo(VisionRunWords.NODE_FAULT));
            Assert.That(main.Fate(2), Is.EqualTo(VisionRunWords.REFUSED));
            Assert.That(main.Fate(3), Is.EqualTo(VisionRunWords.NO_ANSWER));
        });
    }

    #endregion

    #region Dispute Tests

    [Test]
    public void ChunksWhoseFirstAnswersDisagreeGoToADisputeTest()
    {
        var main = Round(VisionRunWords.MAIN, 5);
        Take(main, 0, Copy(A), Copy(A));
        Take(main, 1, Copy(A), Copy(B));
        Take(main, 2, Copy(A), Copy(SHIFTED));
        Take(main, 3, Copy(A));
        Take(main, 4, Copy(A), Copy(A));
        var repair = Round(VisionRunWords.REPAIR, 0, issued: [3]);
        Take(repair, 3, Copy(C, VisionRunWords.REPAIR), Copy(C, VisionRunWords.REPAIR));
        main.Surplus.Add(4);

        Assert.That(VisionSettlement.Disputes(main, repair), Is.EqualTo(new[] { 2, 3, 4 }),
            "1 agrees within the tolerance; 2 differs; 3's lone answer differs from the repair round's; 4 came back with a surplus");
    }

    #endregion

    #region Tools

    private static VisionRound Round(string name, int chunks, IReadOnlyList<int>? issued = null)
    {
        return new VisionRound
        {
            Name = name,
            CopiesAsked = name == VisionRunWords.DISPUTE ? VisionRulings.DISPUTE_COPIES : VisionRulings.SAMPLE_COPIES,
            Issued = issued ?? [.. Enumerable.Range(0, chunks)]
        };
    }

    private static void Take(VisionRound round, int chunk, params VisionCopy[] copies)
    {
        round.Copies[chunk] = [.. copies];
        round.Answers[chunk] = [.. copies.Select(copy => copy.Answer)];
        round.Returned[chunk] = round.ReturnedFor(chunk) + copies.Length;
    }

    private static void Refuse(VisionRound round, int chunk, string word)
    {
        Put(round, chunk, new VisionLedgerAnswerData { Round = round.Name, Bound = true, Refusal = word });
        round.Rejected.Add(word);
    }

    private static void Fault(VisionRound round, int chunk)
    {
        Put(round, chunk, new VisionLedgerAnswerData { Round = round.Name, Bound = true, Fault = RenderAnnotatedFault.BLENDER_FAILED });
        round.Faults.Add(RenderAnnotatedFault.BLENDER_FAILED);
    }

    private static void Put(VisionRound round, int chunk, VisionLedgerAnswerData answer)
    {
        if (!round.Answers.TryGetValue(chunk, out var answers))
            round.Answers[chunk] = answers = [];

        answers.Add(answer);
        round.Returned[chunk] = round.ReturnedFor(chunk) + 1;
    }

    #endregion
}
