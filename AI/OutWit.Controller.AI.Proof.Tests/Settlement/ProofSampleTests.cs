using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The seeded samples: how many rows a rate takes, that the same seed takes the same rows whatever their order and
/// another seed others, that the two samples are drawn apart, and that the rank is what its description says, so that
/// anybody can make a run's samples again from its report.
/// </summary>
[TestFixture]
public sealed class ProofSampleTests
{
    #region Constants

    private const string SEED = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";

    private const string OTHER = "ffeeddccbbaa99887766554433221100ffeeddccbbaa99887766554433221100";

    #endregion

    #region Count Tests

    [TestCase(0, 500, 0)]
    [TestCase(-1, 500, 0)]
    [TestCase(double.NaN, 500, 0)]
    [TestCase(1, 300, 300)]
    [TestCase(2, 300, 300)]
    [TestCase(0.02, 0, 0)]
    [TestCase(0.02, 30, 30)]
    [TestCase(0.02, 50, 50)]
    [TestCase(0.02, 1000, 50)]
    [TestCase(0.02, 2500, 50)]
    [TestCase(0.02, 3001, 61)]
    [TestCase(0.07, 100, 50)]
    [TestCase(0.07, 1000, 70)]
    [TestCase(0.5, 1000, 500)]
    [TestCase(0.55, 100, 55)]
    [TestCase(0.56, 100, 56)]
    [TestCase(1e-9, 10, 10)]
    public void TheShareIsAtLeastFiftyAndNeverMoreThanTheEligibleTest(double rate, int eligible, int sampled)
    {
        var chosen = ProofSample.Rechecked(SEED, [.. Enumerable.Range(0, eligible)], rate);
        var accepted = ProofSample.RecheckedAccepted(SEED, [.. Enumerable.Range(0, eligible)], rate);

        Assert.That(chosen, Has.Count.EqualTo(sampled));
        Assert.That(chosen, Is.Ordered.And.Unique);
        Assert.That(accepted, Has.Count.EqualTo(sampled), "the accepted rows are sampled by the same rule");
    }

    [TestCase(0.02, 0, 0)]
    [TestCase(0.0, 1_000, 0)]
    [TestCase(0.02, 3, 3)]
    [TestCase(0.02, 99, 99)]
    [TestCase(0.02, 1_000, 100)]
    [TestCase(0.02, 10_000, 250)]
    [TestCase(0.5, 1_000, 550)]
    [TestCase(1.0, 1_000, 1_000)]
    public void TheTwoSamplesTogetherTakeAtMostTheirBoundTest(double rate, int rows, int most)
    {
        Assert.That(ProofSample.MostRechecked(rate, rows), Is.EqualTo(most));

        // However the rows fall into accepted ones and others, the two samples take no more.
        var taken = Enumerable.Range(0, rows + 1).Max(accepted => ProofSample.Count(rate, accepted, ProofSample.LEAST_RECHECKS) + ProofSample.Count(rate, rows - accepted, ProofSample.LEAST_RECHECKS));
        Assert.That(taken, Is.LessThanOrEqualTo(most));
    }

    [TestCase(0, 40, 0)]
    [TestCase(0.25, 40, 10)]
    [TestCase(0.07, 100, 7)]
    [TestCase(0.01, 1, 1)]
    [TestCase(1, 40, 40)]
    public void ConfirmationsHaveNoLeastTest(double rate, int eligible, int sampled)
    {
        Assert.That(ProofSample.Confirmed(SEED, [.. Enumerable.Range(0, eligible)], rate), Has.Count.EqualTo(sampled));
    }

    #endregion

    #region Choice Tests

    [Test]
    public void TheSameSeedTakesTheSameRowsWhateverTheirOrderTest()
    {
        var rows = Enumerable.Range(0, 4000).ToList();
        var first = ProofSample.Rechecked(SEED, rows, 0.02);
        var again = ProofSample.Rechecked(SEED, [.. Enumerable.Reverse(rows)], 0.02);

        Assert.Multiple(() =>
        {
            Assert.That(first, Has.Count.EqualTo(80));
            Assert.That(again, Is.EqualTo(first));
            Assert.That(first, Is.Not.EqualTo(Enumerable.Range(0, 80)), "a sample, not the first rows");
        });
    }

    [Test]
    public void AnotherSeedAndAnotherPurposeTakeOthersTest()
    {
        var rows = Enumerable.Range(0, 4000).ToList();
        var one = ProofSample.Rechecked(SEED, rows, 0.1);

        Assert.Multiple(() =>
        {
            Assert.That(ProofSample.Rechecked(OTHER, rows, 0.1).Intersect(one).Count(), Is.LessThan(one.Count / 2));
            Assert.That(ProofSample.Confirmed(SEED, rows, 0.1).Intersect(one).Count(), Is.LessThan(one.Count / 2));
            Assert.That(ProofSample.RecheckedAccepted(SEED, rows, 0.1).Intersect(one).Count(), Is.LessThan(one.Count / 2), "the accepted rows' sample has a purpose of its own");
        });
    }

    [Test]
    public void TheRankIsWhatItsDescriptionSaysTest()
    {
        // Byte by byte as the description has it, by a reader of its own.
        static byte[] Number(int value)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(bytes, value);
            return bytes;
        }

        byte[] encoding = [1, .. Number(18), .. "proof.plan.recheck"u8, .. Number(64), .. Encoding.ASCII.GetBytes(SEED), 0, 0, 0, 0, .. Number(70_000)];
        Assert.That(ProofSample.Rank(ProofSample.RECHECK, SEED, 70_000), Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(encoding))));

        var ranked = Enumerable.Range(0, 300).OrderBy(index => ProofSample.Rank(ProofSample.CONFIRM, SEED, index), StringComparer.Ordinal).Take(30).Order();
        Assert.That(ProofSample.Confirmed(SEED, [.. Enumerable.Range(0, 300)], 0.1), Is.EqualTo(ranked), "the rows of the lowest ranks");
    }

    [TestCase(SEED, true)]
    [TestCase("", false)]
    [TestCase(null, false)]
    [TestCase("0011", false)]
    [TestCase("00112233445566778899AABBCCDDEEFF00112233445566778899aabbccddeeff", false)]
    public void ASeedIsSixtyFourDigitsTest(string? text, bool seed)
    {
        Assert.That(ProofSample.IsSeed(text), Is.EqualTo(seed));
    }

    [Test]
    public void TheEligibleVerdictsAreThoseOfAnAnswerThatIsNoAcceptanceTest()
    {
        Assert.That(ProofSample.ELIGIBLE, Is.EquivalentTo(ProofResultWords.VERDICTS.Except([ProofResultWords.ACCEPTED, ProofResultWords.UNDETERMINED, ProofResultWords.NONE])));
    }

    #endregion
}
