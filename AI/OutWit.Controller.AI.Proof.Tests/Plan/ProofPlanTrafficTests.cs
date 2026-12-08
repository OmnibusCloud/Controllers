using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// What a run moves, reckoned from its taken items and their challenges: every accepted item's export goes
/// to the server, the confirmed ones' from it twice, the challenges' there three times and back twice.
/// </summary>
[TestFixture]
public sealed class ProofPlanTrafficTests
{
    #region Tests

    // An item the sample of the accepted checks again sends two more exports: fifty of a few hundred, two in a hundred of more.
    [TestCase(1, 1, 30, 20, "30 MB", "20 MB")]
    [TestCase(100, 1, 1_369, 1_366, "1.4 GB", "1.4 GB")]
    [TestCase(100, 100, 2_320, 2_000, "2.3 GB", "2.0 GB")]
    [TestCase(636, 512, 9_920, 11_926, "9.9 GB", "12 GB")]
    [TestCase(1_000, 1_000, 17_080, 20_000, "17 GB", "20 GB")]
    [TestCase(1_000_000, 1_000_000, 16_672_000, 20_000_000, "16,672 GB", "20,000 GB")]
    public void EveryTakenItemIsReckonedAsAcceptedTest(int items, int challenges, long sent, long fetched, string sentWords, string fetchedWords)
    {
        var traffic = ProofPlanTraffic.Of(items, challenges, new ProofCheckOptionsData());

        Assert.That((traffic.SentMegabytes, traffic.FetchedMegabytes), Is.EqualTo((sent, fetched)));
        Assert.That(traffic.Describe(), Does.Contain($"about {sentWords} of exports to the server").And.Contain($"about {fetchedWords} from it"));
    }

    [Test]
    public void ASampleOfConfirmationsFetchesLessAndSendsFewerChallengesTest()
    {
        var all = ProofPlanTraffic.Of(1_000, 1_000, new ProofCheckOptionsData());
        var tenth = ProofPlanTraffic.Of(1_000, 1_000, new ProofCheckOptionsData { Confirm = ProofConfirm.Sample, ConfirmRate = 0.1 });
        var none = ProofPlanTraffic.Of(1_000, 1_000, new ProofCheckOptionsData { Confirm = ProofConfirm.Sample, ConfirmRate = 0 });

        Assert.Multiple(() =>
        {
            Assert.That(tenth.FetchedMegabytes, Is.EqualTo(all.FetchedMegabytes / 10));
            Assert.That(tenth.SentMegabytes, Is.EqualTo(6_800 + 680 + 960), "every accepted item's export goes to the server, whoever confirms it");
            Assert.That((none.SentMegabytes, none.FetchedMegabytes), Is.EqualTo((6_800L + 680L, 0L)));
            Assert.That(ProofPlanTraffic.Of(1_000, 1_000, new ProofCheckOptionsData { ConfirmRate = 0.1 }).FetchedMegabytes, Is.EqualTo(all.FetchedMegabytes), "the share counts with 'sample' only");
        });
    }

    [TestCase(0.0, 6_800L)]
    [TestCase(0.02, 6_800L + 680L)]
    [TestCase(0.5, 6_800L + 6_800L)]
    [TestCase(1.0, 3 * 6_800L)]
    public void AnAcceptedItemCheckedAgainSendsTwoMoreExportsTest(double rate, long sent)
    {
        var options = new ProofCheckOptionsData { Confirm = ProofConfirm.Sample, ConfirmRate = 0, RecheckRate = rate };
        Assert.That(ProofPlanTraffic.Of(1_000, 1_000, options).SentMegabytes, Is.EqualTo(sent));
    }

    [Test]
    public void TheFiguresAreMarkedAsTypicalTest()
    {
        Assert.That(ProofPlanTraffic.FIGURES, Is.EqualTo("The sizes are typical figures and not a bound: an accepted item's export is 44 MB at the median (the largest measured 255 MB) and travels as 6.8 MB, "
                                                         + "a challenge's is 20 MB and travels as 3.2 MB; work that is sent again adds to them."));
    }

    [Test]
    public void AnExportTravelsSmallerByTheFactorTheNodesJobMeasuresTest()
    {
        Assert.That(ProofPlanTraffic.ITEM_PACKED_KILOBYTES / 1_000.0, Is.EqualTo(43.6 / ProofPlanTraffic.PACKED).Within(0.05));
        Assert.That(ProofPlanTraffic.CHALLENGE_PACKED_KILOBYTES / 1_000.0, Is.EqualTo(20.3 / ProofPlanTraffic.PACKED).Within(0.05));
    }

    #endregion
}
