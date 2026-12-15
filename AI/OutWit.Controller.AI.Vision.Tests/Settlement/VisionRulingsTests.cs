using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.AI.Vision.Tests.Mock;
using static OutWit.Controller.AI.Vision.Tests.Settlement.VisionSettleCases;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>
/// The settlement of a chunk by its copies, on answers alone (no engine, no blob): every rule of the settlement under
/// the tolerance, and the rules it takes from Smt where it is silent.
/// </summary>
[TestFixture]
public sealed class VisionRulingsTests
{
    #region Variant Tests

    [Test]
    public void TheVariantsCompareAsTheCasesNeedTest()
    {
        var compared = new Dictionary<(string, string), string>();
        foreach (var (x, y) in new[] { (A, B), (B, C), (A, C), (A, D), (B, D), (A, SHIFTED), (B, SHIFTED) })
            compared[(x, y)] = VisionRowComparison.CompareChunks(Rows(x), Rows(y));

        Assert.Multiple(() =>
        {
            Assert.That(compared[(A, B)], Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(compared[(B, C)], Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(compared[(A, C)], Is.EqualTo(VisionRowComparison.DIFFER), "A agrees with B and B with C, but A not with C");
            Assert.That(compared[(A, D)], Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(compared[(B, D)], Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(compared[(A, SHIFTED)], Is.EqualTo(VisionRowComparison.DIFFER));
            Assert.That(compared[(B, SHIFTED)], Is.EqualTo(VisionRowComparison.DIFFER));
            Assert.That(new[] { A, B, C, D, SHIFTED }.Select(Digest).Distinct().Count(), Is.EqualTo(5));
        });
    }

    #endregion

    #region Sampled Chunk Tests

    [Test]
    public void TwoCopiesWithEqualDigestsAreAgreedTest()
    {
        var (chunk, chosen) = Settle(Case([Copy(A, archive: "2"), Copy(A, archive: "1")]));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.Assurance, Is.EqualTo(VisionRunWords.AGREED));
            Assert.That(chunk.Agreement, Is.EqualTo(VisionRowComparison.DIGEST));
            Assert.That(chunk.DisputeCause, Is.Empty);
            Assert.That(chosen!.ImagesSha256, Is.EqualTo(Sha256("1")), "the first by the ascending SHA-256 of its archive");
            Assert.That(chunk.ImagesSha256, Is.EqualTo(Sha256("1")));
            Assert.That(chunk.LabelDigest, Is.EqualTo(Digest(A)));
            Assert.That(chunk.Answers.Select(answer => answer.Lie), Is.All.False);
        });
    }

    [Test]
    public void TwoCopiesWithinTheToleranceAreAgreedTest()
    {
        var (chunk, chosen) = Settle(Case([Copy(A, archive: "2"), Copy(B, archive: "1")]));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.Assurance, Is.EqualTo(VisionRunWords.AGREED), "equal digests, or every frame within the tolerance");
            Assert.That(chunk.Agreement, Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(chunk.DisputeCause, Is.Empty, "no dispute");
            Assert.That(chunk.LabelDigest, Is.EqualTo(Digest(B)), "the settled digest is the chosen answer's");
            Assert.That(chosen!.LabelDigest, Is.EqualTo(Digest(B)));
            Assert.That(chunk.Frames.Select(frame => frame.LabelDigest), Is.EqualTo(Rows(B).Select(row => row.LabelDigest)), "the frames are the chosen answer's");
            Assert.That(chunk.Answers.Select(answer => answer.Lie), Is.All.False, "an answer within the tolerance is never a lie");
        });
    }

    [Test]
    public void CopiesTheBindingDoesNotShowAsTwoMachinesAreUnboundTest()
    {
        var (unbound, _) = Settle(Case([Copy(A, bound: false), Copy(A, bound: false)]));
        var (oneUnbound, _) = Settle(Case([Copy(A), Copy(A, VisionRunWords.REPAIR, bound: false)]));
        var (repaired, _) = Settle(Case([Copy(A), Copy(A, VisionRunWords.REPAIR), Copy(A, VisionRunWords.REPAIR)]));

        Assert.Multiple(() =>
        {
            Assert.That(unbound.Assurance, Is.EqualTo(VisionRunWords.UNBOUND), "the platform did not tell: compared, never counted as two machines");
            Assert.That(oneUnbound.Assurance, Is.EqualTo(VisionRunWords.UNBOUND), "an unbound copy among them");
            Assert.That(repaired.Assurance, Is.EqualTo(VisionRunWords.AGREED), "two bound answers of the repair round");
        });
    }

    [Test]
    public void BoundCopiesOfTwoFanOutsAreOneCopyTest()
    {
        var (acrossRounds, _) = Settle(Case([Copy(A), Copy(B, VisionRunWords.REPAIR)]));

        Assert.Multiple(() =>
        {
            Assert.That(acrossRounds.Assurance, Is.EqualTo(VisionRunWords.ONE_COPY),
                "Smt's rule: Grid keeps copies apart within one fan-out, not across two, so they may be one machine's");
            Assert.That(acrossRounds.Agreement, Is.EqualTo(VisionRowComparison.TOLERANCE), "compared, and they agree");
            Assert.That(acrossRounds.DisputeCause, Is.Empty);
        });
    }

    [Test]
    public void ASingleAnswerIsOneCopyTest()
    {
        var (chunk, _) = Settle(Case([Copy(SHIFTED)]));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.Assurance, Is.EqualTo(VisionRunWords.ONE_COPY));
            Assert.That(chunk.Agreement, Is.Empty);
            Assert.That(chunk.LabelDigest, Is.EqualTo(Digest(SHIFTED)), "an unsampled chunk carries its structural checks only");
        });
    }

    [Test]
    public void AChunkWithoutAnAnswerHasNoResultTest()
    {
        var (chunk, chosen) = Settle(Case([]));

        Assert.Multiple(() =>
        {
            Assert.That(chosen, Is.Null);
            Assert.That(chunk.Assurance, Is.Empty);
            Assert.That(chunk.Frames.Select(frame => frame.Status), Is.All.EqualTo(VisionRunWords.NO_RESULT));
            Assert.That(chunk.Frames.Select(frame => frame.Frame), Is.EqualTo(FRAMES));
        });
    }

    #endregion

    #region Dispute Tests

    [Test]
    public void CopiesThatDifferGoToADisputeTest()
    {
        var first = new VisionFirstAnswers([Copy(A), Copy(SHIFTED)], TwoMachines: true, Surplus: false);
        var close = new VisionFirstAnswers([Copy(A), Copy(B)], TwoMachines: true, Surplus: false);
        var surplus = new VisionFirstAnswers([Copy(A), Copy(A), Copy(A)], TwoMachines: true, Surplus: true);

        Assert.Multiple(() =>
        {
            Assert.That(VisionRulings.Cause(first, new VisionAgreement()), Is.EqualTo(VisionRunWords.DIGESTS_DIFFER));
            Assert.That(VisionRulings.Cause(close, new VisionAgreement()), Is.Null, "within the tolerance: no dispute");
            Assert.That(VisionRulings.Cause(surplus, new VisionAgreement()), Is.EqualTo(VisionRunWords.SURPLUS), "more answers than asked for, whatever they say");
        });
    }

    [Test]
    public void TwoOfThreeAgreeingAreTheMajorityAndTheOtherIsALieTest()
    {
        var liar = Copy(SHIFTED);
        var lieAgain = Copy(SHIFTED, VisionRunWords.DISPUTE);
        var (chunk, chosen) = Settle(Case([Copy(A), liar], [Copy(A, VisionRunWords.DISPUTE), Copy(A, VisionRunWords.DISPUTE), lieAgain]));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.DisputeCause, Is.EqualTo(VisionRunWords.DIGESTS_DIFFER));
            Assert.That(chunk.DisputeOutcome, Is.EqualTo(VisionRunWords.RESOLVED));
            Assert.That(chunk.Assurance, Is.EqualTo(VisionRunWords.RESOLVED));
            Assert.That(chunk.Agreement, Is.EqualTo(VisionRowComparison.DIGEST));
            Assert.That(chunk.LabelDigest, Is.EqualTo(Digest(A)));
            Assert.That(chosen!.LabelDigest, Is.EqualTo(Digest(A)));
            Assert.That(liar.Answer.Lie && lieAgain.Answer.Lie, Is.True, "a taken answer that does not agree with the settled one, in every round");
            Assert.That(chunk.Answers.Count(answer => answer.Lie), Is.EqualTo(2));
            Assert.That(chunk.FramesThatDiffer, Is.EqualTo(new[] { 1 }), "frame 1 is the one moved");
            Assert.That(chunk.FramesBeyondTolerance, Is.EqualTo(new[] { 1 }), "and it is moved beyond the tolerance");
        });
    }

    [Test]
    public void FramesBeyondToleranceLeaveOutAnHonestPlatformsDifferenceTest()
    {
        // The liar moves frame 3's object; its copy of frame 1 is another platform's, one boundary pixel apart.
        var (chunk, _) = Settle(Case([Copy(A), Copy(NOISY_SHIFTED)],
            [Copy(A, VisionRunWords.DISPUTE), Copy(A, VisionRunWords.DISPUTE), Copy(NOISY_SHIFTED, VisionRunWords.DISPUTE)]));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.DisputeOutcome, Is.EqualTo(VisionRunWords.RESOLVED));
            Assert.That(chunk.FramesThatDiffer, Is.EqualTo(new[] { 1, 3 }), "every digest that differs");
            Assert.That(chunk.FramesBeyondTolerance, Is.EqualTo(new[] { 3 }), "only the frame the lie is in");
        });
    }

    [Test]
    public void ThreeDigestsWithinTheToleranceAreAMajorityOfThreeTest()
    {
        var votes = new[] { Copy(A, VisionRunWords.DISPUTE), Copy(B, VisionRunWords.DISPUTE), Copy(D, VisionRunWords.DISPUTE) };
        var (chunk, _) = Settle(Case([Copy(A), Copy(SHIFTED)], votes));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.DisputeOutcome, Is.EqualTo(VisionRunWords.RESOLVED), "every two agree: resolved, not no_majority");
            Assert.That(chunk.Agreement, Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(votes.Select(vote => vote.Answer.Lie), Is.All.False, "a lie within the tolerance is not a lie");
            Assert.That(chunk.Answers.Count(answer => answer.Lie), Is.EqualTo(1), "the moved object only");
        });
    }

    [Test]
    public void AnAgreementThatIsNotTransitiveIsNoMajorityTest()
    {
        var votes = new[] { Copy(A, VisionRunWords.DISPUTE), Copy(B, VisionRunWords.DISPUTE), Copy(C, VisionRunWords.DISPUTE) };
        var (chunk, chosen) = Settle(Case([Copy(A), Copy(SHIFTED)], votes));

        Assert.Multiple(() =>
        {
            Assert.That(VisionRulings.Majority(votes, new VisionAgreement()), Is.Null, "A agrees with B, B with C, A not with C");
            Assert.That(chunk.DisputeOutcome, Is.EqualTo(VisionRunWords.NO_MAJORITY));
            Assert.That(chosen, Is.Null);
            Assert.That(chunk.Assurance, Is.Empty);
            Assert.That(chunk.LabelDigest, Is.Empty);
            Assert.That(chunk.Frames.Select(frame => frame.Status), Is.All.EqualTo(VisionRunWords.DISPUTED));
            Assert.That(chunk.Answers.Select(answer => answer.Lie), Is.All.False, "nobody is counted as lying while a dispute stands");
        });
    }

    [Test]
    public void NoTwoAgreeingIsNoMajorityTest()
    {
        var votes = new[] { Copy(A, VisionRunWords.DISPUTE), Copy(C, VisionRunWords.DISPUTE), Copy(SHIFTED, VisionRunWords.DISPUTE) };
        var (chunk, _) = Settle(Case([Copy(A), Copy(SHIFTED)], votes));

        Assert.That(chunk.DisputeOutcome, Is.EqualTo(VisionRunWords.NO_MAJORITY));
    }

    [Test]
    public void TwoAnswersOfThreeAreEnoughWhenTheyAgreeTest()
    {
        var (agreeing, _) = Settle(Case([Copy(A), Copy(SHIFTED)], [Copy(A, VisionRunWords.DISPUTE), Copy(B, VisionRunWords.DISPUTE)]));
        var (differing, _) = Settle(Case([Copy(A), Copy(SHIFTED)], [Copy(A, VisionRunWords.DISPUTE), Copy(SHIFTED, VisionRunWords.DISPUTE)]));

        Assert.Multiple(() =>
        {
            Assert.That(agreeing.DisputeOutcome, Is.EqualTo(VisionRunWords.RESOLVED), "Smt's rule: a majority of two");
            Assert.That(differing.DisputeOutcome, Is.EqualTo(VisionRunWords.NO_MAJORITY));
        });
    }

    [Test]
    public void FewerThanTwoAnswersAreTooFewCopiesTest()
    {
        var (one, _) = Settle(Case([Copy(A), Copy(SHIFTED)], [Copy(A, VisionRunWords.DISPUTE)]));
        var (none, _) = Settle(Case([Copy(A), Copy(SHIFTED)]));

        Assert.Multiple(() =>
        {
            Assert.That(one.DisputeOutcome, Is.EqualTo(VisionRunWords.TOO_FEW_COPIES));
            Assert.That(none.DisputeOutcome, Is.EqualTo(VisionRunWords.TOO_FEW_COPIES), "a chunk the dispute round did not send");
            Assert.That(one.Frames.Select(frame => frame.Status), Is.All.EqualTo(VisionRunWords.DISPUTED));
        });
    }

    [Test]
    public void AMajorityOfAnswersThatMayBeOneMachinesIsSurplusCopiesTest()
    {
        // Two unbound answers agree; the other chunks of the round are short of two answers, which a machine may have
        // given back under this chunk's name: two answers that may be one machine's are not two machines.
        var votes = new[] { Copy(A, VisionRunWords.DISPUTE, bound: false), Copy(A, VisionRunWords.DISPUTE, bound: false), Copy(SHIFTED, VisionRunWords.DISPUTE, bound: false) };
        var (borrowed, _) = Settle(Case([Copy(A), Copy(SHIFTED)], votes, borrowable: 2));
        var (whole, _) = Settle(Case([Copy(A), Copy(SHIFTED)], votes, borrowable: 0));

        Assert.Multiple(() =>
        {
            Assert.That(borrowed.DisputeOutcome, Is.EqualTo(VisionRunWords.SURPLUS_COPIES));
            Assert.That(whole.DisputeOutcome, Is.EqualTo(VisionRunWords.RESOLVED));
        });
    }

    [Test]
    public void TheChosenAnswerIsTheFirstByItsArchiveAmongThoseAgreeingWithTheMajorityTest()
    {
        // The first round's honest answer has the smallest archive digest of all, the liar's a smaller one than the majority's.
        var honest = Copy(A, archive: "honest");
        var liar = Copy(SHIFTED, archive: "liar");
        var votes = new[] { Copy(A, VisionRunWords.DISPUTE, archive: "vote-1"), Copy(A, VisionRunWords.DISPUTE, archive: "vote-2"), Copy(SHIFTED, VisionRunWords.DISPUTE, archive: "vote-3") };
        var agreeing = new[] { honest, votes[0], votes[1] }.OrderBy(copy => copy.ImagesSha256, StringComparer.Ordinal).First();
        var (chunk, chosen) = Settle(Case([honest, liar], votes));

        Assert.Multiple(() =>
        {
            Assert.That(chosen, Is.SameAs(agreeing), "among every answer that agrees with the majority, the first by the SHA-256 of its archive");
            Assert.That(chunk.ImagesSha256, Is.EqualTo(agreeing.ImagesSha256));
            Assert.That(chunk.ImagesBlobId, Is.EqualTo(agreeing.ImagesBlobId));
            Assert.That(chunk.AnnotationsSha256, Is.EqualTo(agreeing.AnnotationsSha256));
        });
    }

    [Test]
    public void ASurplusIsSettledByThreeMoreMachinesTest()
    {
        var (chunk, _) = Settle(Case([Copy(A), Copy(A), Copy(A)], [Copy(A, VisionRunWords.DISPUTE), Copy(A, VisionRunWords.DISPUTE), Copy(A, VisionRunWords.DISPUTE)], surplus: true));

        Assert.Multiple(() =>
        {
            Assert.That(chunk.DisputeCause, Is.EqualTo(VisionRunWords.SURPLUS));
            Assert.That(chunk.DisputeOutcome, Is.EqualTo(VisionRunWords.RESOLVED));
            Assert.That(chunk.FramesThatDiffer, Is.Empty, "its answers agree");
            Assert.That(chunk.Answers.Select(answer => answer.Lie), Is.All.False);
        });
    }

    [Test]
    public void AFrameWithAnIndexTheManifestDoesNotMapIsStructuralTest()
    {
        var manifest = VisionRigFrames.Manifest();
        manifest.Instances.RemoveAll(instance => instance.PassIndex == 3);
        var ruling = VisionRulings.Settle(Case([Copy(A)]), manifest);
        var frames = ruling.Chunk.Frames;

        Assert.Multiple(() =>
        {
            Assert.That(frames.Where(frame => frame.Status == VisionRunWords.STRUCTURAL).Select(frame => frame.Structural), Is.All.EqualTo(VisionRunWords.INDEX_UNMAPPED));
            Assert.That(frames.Count(frame => frame.Status == VisionRunWords.STRUCTURAL), Is.EqualTo(FRAMES.Count(frame => frame % 5 != 0)), "every frame with pass index 3");
        });
    }

    #endregion
}
