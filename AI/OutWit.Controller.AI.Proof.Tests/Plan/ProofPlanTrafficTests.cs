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

    [TestCase(1, 1, 17, 21, "17 MB", "21 MB")]
    [TestCase(100, 1, 743, 1_473, "743 MB", "1.5 GB")]
    [TestCase(100, 100, 1_733, 2_133, "1.7 GB", "2.1 GB")]
    [TestCase(1_000, 1_000, 17_333, 21_333, "17 GB", "21 GB")]
    [TestCase(1_000_000, 1_000_000, 17_333_333, 21_333_333, "17,333 GB", "21,333 GB")]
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
            Assert.That(tenth.SentMegabytes, Is.EqualTo((1_000 * 44 + 100 * 3 * 20) / 6), "every accepted item's export goes to the server, whoever confirms it");
            Assert.That((none.SentMegabytes, none.FetchedMegabytes), Is.EqualTo((1_000L * 44 / 6, 0L)));
            Assert.That(ProofPlanTraffic.Of(1_000, 1_000, new ProofCheckOptionsData { ConfirmRate = 0.1 }).FetchedMegabytes, Is.EqualTo(all.FetchedMegabytes), "the share counts with 'sample' only");
        });
    }

    [Test]
    public void TheFiguresAreMarkedAsTypicalTest()
    {
        Assert.That(ProofPlanTraffic.FIGURES, Does.StartWith("The sizes are typical figures and not a bound: an accepted item's export is 44 MB at the median (the largest measured 255 MB), a challenge's 20 MB"));
    }

    #endregion
}
