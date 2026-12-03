using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The plan of checks: re-checks sample nothing at a rate of 0, every eligible row at 1, all of
/// fewer than 50 eligible rows, the share rounded up past that, and never a row the set refused,
/// one no node answered or one without a verdict; the same job samples the same rows whatever the
/// order of its rows, another job others, and the confirmations' sample is drawn apart; every
/// accepted row is confirmed with <c>confirm: all</c>, the share of them with <c>sample</c> and the
/// rest are <c>not_asked</c>; rows of one export and one challenge share one confirmation; an
/// accepted row without an export is <c>unavailable</c>; packages hold at most their size and keep
/// a challenge together where it fits.
/// </summary>
[TestFixture]
public sealed class ProofPlanChecksTests
{
    #region Constants

    private const string JOB = "job-0001";

    #endregion

    #region Recheck Tests

    [Test]
    public void ARateOfZeroSamplesNothingTest()
    {
        var plan = ProofPlanChecks.Plan(JOB, Options(recheck: 0), Rows(rejected: 500));

        Assert.Multiple(() =>
        {
            Assert.That(plan.Eligible, Is.EqualTo(500));
            Assert.That(plan.Rechecks, Is.Empty, "no least at a rate of 0");
            Assert.That(plan.RecheckPackages, Is.Empty);
        });
    }

    [Test]
    public void ARateOfOneSamplesEveryEligibleRowTest()
    {
        var rows = Rows(rejected: 300, accepted: 20);

        var plan = ProofPlanChecks.Plan(JOB, Options(recheck: 1), rows);

        Assert.That(plan.Rechecks, Is.EqualTo(rows.Where(row => row.Verdict != ProofResultWords.ACCEPTED).Select(row => row.Index)));
    }

    [TestCase(30, 0.02, 30)]
    [TestCase(50, 0.02, 50)]
    [TestCase(1000, 0.02, 50)]
    [TestCase(2500, 0.02, 50)]
    [TestCase(3001, 0.02, 61)]
    [TestCase(100, 0.07, 50)]
    [TestCase(1000, 0.07, 70)]
    [TestCase(1000, 0.5, 500)]
    [TestCase(100, 0.55, 55)]
    [TestCase(100, 0.56, 56)]
    [TestCase(10, 1e-9, 10)]
    public void TheShareIsAtLeastFiftyAndNeverMoreThanTheEligibleTest(int eligible, double rate, int sampled)
    {
        var plan = ProofPlanChecks.Plan(JOB, Options(recheck: rate), Rows(rejected: eligible));

        Assert.Multiple(() =>
        {
            Assert.That(plan.Rechecks, Has.Count.EqualTo(sampled));
            Assert.That(plan.Rechecks, Is.Ordered.And.Unique);
            Assert.That(ProofPlanSample.Count(rate, eligible, ProofPlanChecks.LEAST_RECHECKS), Is.EqualTo(sampled));
        });
    }

    [TestCase(ProofRunWords.OK, ProofResultWords.REJECTED, true)]
    [TestCase(ProofRunWords.OK, ProofResultWords.INCOMPLETE, true)]
    [TestCase(ProofRunWords.OK, ProofResultWords.AXIOMS_REFUSED, true)]
    [TestCase(ProofRunWords.OK, ProofResultWords.STATEMENT_MISMATCH, true)]
    [TestCase(ProofRunWords.OK, ProofResultWords.CHALLENGE_ERROR, true)]
    [TestCase(ProofRunWords.OK, ProofResultWords.BUDGET, true)]
    [TestCase(ProofRunWords.OK, ProofResultWords.ACCEPTED, false)]
    [TestCase(ProofRunWords.OK, ProofResultWords.UNDETERMINED, false)]
    [TestCase(ProofRunWords.OK, ProofResultWords.NONE, false)]
    [TestCase(ProofRunWords.OK, "", false)]
    [TestCase(ProofRunWords.OK, "a word of no list", false)]
    [TestCase(ProofRunWords.REFUSED, ProofResultWords.NONE, false)]
    [TestCase(ProofRunWords.REFUSED, ProofResultWords.REJECTED, false)]
    [TestCase(ProofRunWords.NO_RESULT, ProofResultWords.NONE, false)]
    [TestCase(ProofRunWords.NO_RESULT, ProofResultWords.REJECTED, false)]
    [TestCase(ProofRunWords.DISPUTED, ProofResultWords.NONE, false)]
    [TestCase(ProofRunWords.DISPUTED, ProofResultWords.REJECTED, false)]
    public void ARowIsEligibleByItsStatusAndItsVerdictTest(string status, string verdict, bool eligible)
    {
        // Beside a row that always is, so that the sample is never empty for another reason.
        var plan = ProofPlanChecks.Plan(JOB, Options(recheck: 1), [Row(0, ProofRunWords.OK, ProofResultWords.REJECTED), Row(1, status, verdict)]);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Eligible, Is.EqualTo(eligible ? 2 : 1));
            Assert.That(plan.Rechecks, Is.EqualTo(eligible ? new[] { 0, 1 } : [0]));
        });
    }

    [Test]
    public void TheSameJobSamplesTheSameRowsWhateverTheirOrderTest()
    {
        var rows = Rows(rejected: 4000);
        var reversed = Enumerable.Reverse(rows).ToList();

        var first = ProofPlanChecks.Plan(JOB, Options(recheck: 0.02), rows);
        var again = ProofPlanChecks.Plan(JOB, Options(recheck: 0.02), reversed);

        Assert.Multiple(() =>
        {
            Assert.That(first.Rechecks, Has.Count.EqualTo(80));
            Assert.That(again.Rechecks, Is.EqualTo(first.Rechecks));
            Assert.That(first.Rechecks, Is.Not.EqualTo(Enumerable.Range(0, 80)), "a sample, not the first rows");
        });
    }

    [Test]
    public void TwoJobsSampleOtherRowsTest()
    {
        var rows = Rows(rejected: 4000);

        var one = ProofPlanChecks.Plan(JOB, Options(recheck: 0.02), rows);
        var two = ProofPlanChecks.Plan("job-0002", Options(recheck: 0.02), rows);

        Assert.Multiple(() =>
        {
            Assert.That(two.Rechecks, Has.Count.EqualTo(one.Rechecks.Count));
            Assert.That(two.Rechecks.Intersect(one.Rechecks).Count(), Is.LessThan(one.Rechecks.Count / 2));
        });
    }

    #endregion

    #region Confirmation Tests

    [Test]
    public void ConfirmAllConfirmsEveryAcceptedRowTest()
    {
        var rows = Rows(rejected: 10, accepted: 40);

        var plan = ProofPlanChecks.Plan(JOB, Options(confirm: ProofConfirm.All, confirmRate: 0.1), rows);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Confirmations.SelectMany(confirmation => confirmation.Rows).Order(), Is.EqualTo(Accepted(rows)), "every accepted row, whatever the rate");
            Assert.That(plan.NotAsked, Is.Empty);
            Assert.That(plan.Unavailable, Is.Empty);
        });
    }

    [Test]
    public void ConfirmSampleConfirmsTheShareAndLeavesTheRestNotAskedTest()
    {
        var rows = Rows(rejected: 10, accepted: 40);

        var plan = ProofPlanChecks.Plan(JOB, Options(confirm: ProofConfirm.Sample, confirmRate: 0.25), rows);
        var again = ProofPlanChecks.Plan(JOB, Options(confirm: ProofConfirm.Sample, confirmRate: 0.25), rows);
        var none = ProofPlanChecks.Plan(JOB, Options(confirm: ProofConfirm.Sample, confirmRate: 0), rows);
        var exact = ProofPlanChecks.Plan(JOB, Options(confirm: ProofConfirm.Sample, confirmRate: 0.07), Rows(rejected: 0, accepted: 100));
        var asked = plan.Confirmations.SelectMany(confirmation => confirmation.Rows).Order().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(asked, Has.Count.EqualTo(10), "a quarter of 40, with no least");
            Assert.That(plan.NotAsked, Is.EqualTo(Accepted(rows).Except(asked)));
            Assert.That(again.NotAsked, Is.EqualTo(plan.NotAsked), "the same job, the same sample");
            Assert.That(none.Confirmations, Is.Empty);
            Assert.That(none.NotAsked, Is.EqualTo(Accepted(rows)));
            Assert.That(exact.Confirmations, Has.Count.EqualTo(7), "7 % of 100 is 7, not the 8 of a product in double");
            Assert.That(ProofPlanSample.Select(ProofPlanSample.CONFIRM, JOB, Enumerable.Range(0, 1000), 100),
                Is.Not.EqualTo(ProofPlanSample.Select(ProofPlanSample.RECHECK, JOB, Enumerable.Range(0, 1000), 100)), "the two samples are drawn apart");
        });
    }

    [Test]
    public void RowsOfOneExportShareOneConfirmationTest()
    {
        var rows = new List<ProofPlanRow>
        {
            Row(0, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, challenge: "a", digest: "1"),
            Row(1, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, challenge: "a", digest: "1"),
            Row(2, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, challenge: "a", digest: "2"),
            Row(3, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, challenge: "b", digest: "1")
        };

        var plan = ProofPlanChecks.Plan(JOB, Options(), rows);
        var shared = plan.Confirmations.Single(confirmation => confirmation.Rows.Count == 2);
        var policy = ProofConfirmPolicy.STANDARD;

        Assert.Multiple(() =>
        {
            Assert.That(plan.Confirmations, Has.Count.EqualTo(3), "one export of one challenge, one confirmation");
            Assert.That(shared.Rows, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(shared.Key, Is.EqualTo(policy.ConfirmationKey(Key("a"), Digest("1"))));
            Assert.That(shared.ChallengeExportKey, Is.EqualTo(policy.ChallengeExportKey(Key("a"))));
            Assert.That(plan.Confirmations.Select(confirmation => confirmation.Key), Is.Unique);
        });
    }

    [Test]
    public void TheConfirmationKeyHoldsTheJobsEffectivePolicyTest()
    {
        var rows = new[] { Row(0, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true) };

        var standard = ProofPlanChecks.Plan(JOB, Options(), rows).Confirmations.Single();
        var withSorry = ProofPlanChecks.Plan(JOB, Options(axioms: ["sorryAx", .. ProofAxioms.STANDARD]), rows).Confirmations.Single();
        var narrow = ProofPlanChecks.Plan(JOB, Options(axioms: ["propext"]), rows).Confirmations.Single();

        Assert.Multiple(() =>
        {
            Assert.That(withSorry.Key, Is.EqualTo(standard.Key), "sorryAx is permitted by no policy");
            Assert.That(narrow.Key, Is.Not.EqualTo(standard.Key));
            Assert.That(narrow.ChallengeExportKey, Is.Not.EqualTo(standard.ChallengeExportKey), "another policy, another challenge's export");
        });
    }

    [Test]
    public void AnAcceptedRowWithoutAnExportIsUnavailableTest()
    {
        var rows = new[]
        {
            Row(0, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true),
            Row(1, ProofRunWords.OK, ProofResultWords.ACCEPTED),
            Row(2, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, digest: "not a digest")
        };

        var plan = ProofPlanChecks.Plan(JOB, Options(), rows);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Unavailable, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(plan.Confirmations.Single().Rows, Is.EqualTo(new[] { 0 }));
        });
    }

    #endregion

    #region Package Tests

    [Test]
    public void PackagesHoldAtMostTheirSizeAndKeepAChallengeTogetherTest()
    {
        // Challenges of 3, 3, 3 and 9 accepted rows, each row its own export; packages of 5.
        var rows = new List<ProofPlanRow>();
        foreach (var (challenge, count) in new[] { ("a", 3), ("b", 3), ("c", 3), ("d", 9) })
        {
            for (var row = 0; row < count; row++)
                rows.Add(Row(rows.Count, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, challenge: challenge, digest: rows.Count.ToString("x")));
        }

        var plan = ProofPlanChecks.Plan(JOB, Options(), rows, packageSize: 5);
        var packages = plan.ConfirmationPackages.Select(package => package.Select(confirmation => confirmation.ChallengeKey).Distinct().Count()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(plan.ConfirmationPackages.Select(package => package.Count), Is.All.LessThanOrEqualTo(5));
            Assert.That(plan.ConfirmationPackages.Sum(package => package.Count), Is.EqualTo(rows.Count));
            Assert.That(plan.ConfirmationPackages, Has.Count.EqualTo(5), "3, 3, 3, then 9 cut into 5 and 4");
            Assert.That(packages, Is.All.EqualTo(1), "a challenge of 3 is not split, and no two of 3 fit together in 5");
            Assert.That(plan.Confirmations, Is.EqualTo(plan.ConfirmationPackages.SelectMany(package => package)));
        });
    }

    [Test]
    public void RecheckPackagesKeepAChallengeTogetherTest()
    {
        var rows = Enumerable.Range(0, 600).Select(index => Row(index, ProofRunWords.OK, ProofResultWords.REJECTED, challenge: (index % 7).ToString())).ToList();

        var plan = ProofPlanChecks.Plan(JOB, Options(recheck: 1), rows);

        Assert.Multiple(() =>
        {
            Assert.That(plan.RecheckPackages.Select(package => package.Count), Is.All.LessThanOrEqualTo(ProofPlanChecks.MAX_PACKAGE));
            Assert.That(plan.RecheckPackages.SelectMany(package => package).Order(), Is.EqualTo(plan.Rechecks));
            Assert.That(plan.RecheckPackages.Select(package => package.Select(index => index % 7).Distinct().Count()), Is.All.LessThanOrEqualTo(3));
        });
    }

    [Test]
    public void APlanRefusesWhatIsNoPlanTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => ProofPlanChecks.Plan(JOB, Options(), [Row(0, ProofRunWords.OK, ""), Row(0, ProofRunWords.OK, "")]), Throws.ArgumentException);
            Assert.That(() => ProofPlanChecks.Plan(JOB, Options(), [], packageSize: 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => ProofPlanChecks.Plan(JOB, Options(), [], packageSize: ProofPlanChecks.MAX_PACKAGE + 1), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => ProofPlanChecks.Plan(null!, Options(), []), Throws.ArgumentNullException);
            Assert.That(ProofPlanChecks.Plan(JOB, Options(recheck: double.NaN), Rows(rejected: 100)).Rechecks, Has.Count.EqualTo(50), "a rate that is no number is read as the default");
        });
    }

    #endregion

    #region Tools

    private static ProofCheckOptionsData Options(double recheck = ProofCheckOptionsRules.DEFAULT_RECHECK_RATE, ProofConfirm confirm = ProofConfirm.All, double confirmRate = 1,
        List<string>? axioms = null)
    {
        return new ProofCheckOptionsData { RecheckRate = recheck, Confirm = confirm, ConfirmRate = confirmRate, PermittedAxioms = axioms ?? [.. ProofAxioms.STANDARD] };
    }

    private static List<ProofPlanRow> Rows(int rejected, int accepted = 0)
    {
        return
        [
            .. Enumerable.Range(0, rejected).Select(index => Row(index, ProofRunWords.OK, ProofResultWords.REJECTED)),
            .. Enumerable.Range(rejected, accepted).Select(index => Row(index, ProofRunWords.OK, ProofResultWords.ACCEPTED, export: true, digest: index.ToString("x")))
        ];
    }

    private static ProofPlanRow Row(int index, string status, string verdict, bool export = false, string challenge = "a", string digest = "1")
    {
        return new ProofPlanRow
        {
            Index = index,
            Status = status,
            Verdict = verdict,
            ChallengeKey = Key(challenge),
            Theorem = "t_" + challenge,
            ExportSha256 = export ? Digest(digest) : "",
            ExportBytes = export ? 1000 : 0
        };
    }

    private static IEnumerable<int> Accepted(IEnumerable<ProofPlanRow> rows)
    {
        return rows.Where(row => row.Verdict == ProofResultWords.ACCEPTED).Select(row => row.Index);
    }

    private static string Key(string challenge)
    {
        return challenge.PadLeft(64, 'c');
    }

    private static string Digest(string digest)
    {
        return digest.Length < 64 && digest.All(Uri.IsHexDigit) ? digest.ToLowerInvariant().PadLeft(64, '0') : digest;
    }

    #endregion
}
