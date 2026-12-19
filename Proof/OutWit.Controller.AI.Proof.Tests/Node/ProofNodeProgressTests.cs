using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// What a machine's user sees while a share of a job is on it: the steps of the preparation in words and
/// megabytes, then how many of the share's entries are done, over all its packages; a fraction that never
/// goes back and ends at one.
/// </summary>
[TestFixture]
public sealed class ProofNodeProgressTests
{
    #region Word Tests

    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Look), 0, 0, "preparing Lean and Mathlib: looking at what is here already")]
    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Wait), 0, 0, "preparing Lean and Mathlib: waiting for another preparation on this machine")]
    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Fetch), 120_400_000, 560_000_000, "preparing Lean and Mathlib: fetching Lean, 120 of 560 MB")]
    [TestCase(nameof(ProofProfilePartKind.Toolchain), nameof(ProofProfileStage.Unpack), 0, 0, "preparing Lean and Mathlib: unpacking Lean")]
    [TestCase(nameof(ProofProfilePartKind.Library), nameof(ProofProfileStage.Fetch), 0, 544_000_000, "preparing Lean and Mathlib: fetching Mathlib, 0 of 544 MB")]
    [TestCase(nameof(ProofProfilePartKind.Library), nameof(ProofProfileStage.Verify), 0, 0, "preparing Lean and Mathlib: checking Mathlib")]
    [TestCase(nameof(ProofProfilePartKind.Module), nameof(ProofProfileStage.Build), 0, 0, "preparing Lean and Mathlib: building the controller's Lean module")]
    [TestCase(nameof(ProofProfilePartKind.Loop), nameof(ProofProfileStage.Build), 0, 0, "preparing Lean and Mathlib: building the program that runs proofs")]
    [TestCase(nameof(ProofProfilePartKind.Which), nameof(ProofProfileStage.Build), 0, 0, "preparing Lean and Mathlib: building the program a confirmation asks")]
    public void AStepIsSaidInWordsTest(string part, string stage, long done, long total, string words)
    {
        Assert.That(ProofNodeProgressSteps.Words(Enum.Parse<ProofProfilePartKind>(part), Enum.Parse<ProofProfileStage>(stage), done, total), Is.EqualTo(words));
    }

    [Test]
    public void TheStepsMakeOneWholeTest()
    {
        var last = 0d;
        foreach (var part in Enum.GetValues<ProofProfilePartKind>())
        {
            foreach (var stage in new[] { ProofProfileStage.Fetch, ProofProfileStage.Unpack, ProofProfileStage.Verify, ProofProfileStage.Build })
            {
                var begun = ProofNodeProgressSteps.Fraction(part, stage, 0);
                if (begun == 0 && last > 0)
                    continue;

                Assert.That(begun, Is.EqualTo(last).Within(1e-9), $"{part} {stage} begins where the step before it ended");
                last = ProofNodeProgressSteps.Fraction(part, stage, 1);
                Assert.That(last, Is.GreaterThanOrEqualTo(begun));
            }
        }

        Assert.That(last, Is.EqualTo(1).Within(1e-9));
    }

    #endregion

    #region Share Tests

    [Test]
    public void ThePackagesOfOneStepOfAJobAreOnePictureTest()
    {
        var job = Guid.NewGuid();
        var reports = new List<(double Fraction, string Stage)>();
        var log = new ProofTestLogger();
        var first = Enter(job, ProofNodeWork.Check, 3, reports, log);
        var second = Enter(job, ProofNodeWork.Check, 2, reports, log);
        var other = Enter(job, ProofNodeWork.Confirm, 2, [], log);

        Assert.That(second, Is.SameAs(first));
        Assert.That(other, Is.Not.SameAs(first), "another step of the job");

        first.Prepared();
        first.Checked(export: true);
        first.Checked();
        first.Checked();
        first.Leave(0);
        first.Exported();
        second.Checked();
        second.Checked();
        second.Leave(0);
        other.Leave(2);

        Assert.Multiple(() =>
        {
            Assert.That(reports.Select(report => report.Fraction), Is.Ordered);
            Assert.That(reports[^1], Is.EqualTo((1d, "5/5 proofs checked, 1/1 exported")));
            Assert.That(log.Text, Does.Contain("5 proofs checked in 2 package(s)"));
            Assert.That(Enter(job, ProofNodeWork.Check, 1, [], log), Is.Not.SameAs(first), "the share was over");
        });
    }

    [Test]
    public void APreparationThatMakesSomethingHasItsPartOfTheFractionTest()
    {
        var reports = new List<(double Fraction, string Stage)>();
        var progress = Enter(Guid.NewGuid(), ProofNodeWork.Check, 4, reports, new ProofTestLogger());
        progress.Planned(1_100_000_000);
        progress.Step(ProofProfilePartKind.Toolchain, ProofProfileStage.Fetch);
        progress.Step(ProofProfilePartKind.Which, ProofProfileStage.Build);
        var preparing = reports[^1];
        progress.Prepared();
        var prepared = reports[^1];
        progress.Checked();
        progress.Leave(3);

        Assert.Multiple(() =>
        {
            Assert.That(preparing.Stage, Does.StartWith("preparing Lean and Mathlib: "));
            Assert.That(preparing.Fraction, Is.InRange(0.25, ProofNodeProgress.PREPARATION));
            Assert.That(prepared, Is.EqualTo((ProofNodeProgress.PREPARATION, "0/4 proofs checked")));
            Assert.That(reports[^1].Fraction, Is.EqualTo(1).Within(1e-9), "entries nobody will work on here are done");
        });
    }

    [Test]
    public void AProfileThatIsHeldHasNoPartOfTheFractionTest()
    {
        var reports = new List<(double Fraction, string Stage)>();
        var progress = Enter(Guid.NewGuid(), ProofNodeWork.Check, 4, reports, new ProofTestLogger());
        progress.Planned(0);
        progress.Step(ProofProfilePartKind.Toolchain, ProofProfileStage.Look);
        progress.Prepared();
        var prepared = reports[^1].Fraction;
        progress.Leave(0);

        Assert.That(prepared, Is.Zero);
    }

    [Test]
    public void AHostWithoutASinkOfProgressIsFineTest()
    {
        var progress = ProofNodeProgress.Enter(Guid.NewGuid(), ProofNodeWork.Check, 1, null, new ProofTestLogger());

        Assert.That(() =>
        {
            progress.Step(ProofProfilePartKind.Toolchain, ProofProfileStage.Fetch);
            progress.Bytes(ProofProfilePartKind.Toolchain, ProofProfileStage.Fetch, 1, 2);
            progress.Prepared();
            progress.Checked();
            progress.Leave(0);
        }, Throws.Nothing);
    }

    #endregion

    #region Tools

    private static ProofNodeProgress Enter(Guid job, ProofNodeWork work, int entries, List<(double Fraction, string Stage)> reports, ProofTestLogger log)
    {
        return ProofNodeProgress.Enter(job, work, entries, (fraction, stage) => reports.Add((fraction, stage)), log);
    }

    #endregion
}
