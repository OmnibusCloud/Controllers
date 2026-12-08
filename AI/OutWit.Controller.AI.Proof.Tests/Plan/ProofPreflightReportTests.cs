using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The preflight of a set and its options: the set counted as a run reads it, the options as numbers or said
/// to be out of range, the packages, the nominal bound and the sentences, each when it belongs there and not
/// otherwise.
/// </summary>
[TestFixture]
public sealed class ProofPreflightReportTests
{
    #region Constants

    private const string ONE = "theorem one : True := sorry";
    private const string TWO = "theorem two : True := sorry";

    #endregion

    #region Fields

    private string m_path = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_path = Path.Combine(Path.GetTempPath(), $"proof-preflight-{Guid.NewGuid():N}.jsonl");
    }

    [TearDown]
    public void TearDown()
    {
        File.Delete(m_path);
    }

    #endregion

    #region Document Tests

    [Test]
    public void ASetIsCountedAsARunReadsItTest()
    {
        var set = string.Join('\n', Item("a", ONE), "", Item("b", TWO, "by\n  #eval 1"), Item("a", ONE), Item("c", TWO), "{\"id\":\"d\"}", Item("e", ONE));
        var preflight = Of(set, new ProofCheckOptionsData { HardCapSeconds = 90, MaxHeartbeats = 400_000, PermittedAxioms = ["propext", "Quot.sound", "propext"], RecheckRate = 0.1 });

        var expected = new ProofCheckPreflightData
        {
            Runnable = true,
            Rows = 6,
            Accepted = 3,
            Refused = 3,
            BytesRead = Encoding.UTF8.GetByteCount(set),
            BytesReadSha256 = ProofItemSets.Sha256(Encoding.UTF8.GetBytes(set)),
            Challenges = 2,
            RefusalCodes = [ProofCountData.Of("command_not_allowed", 1), ProofCountData.Of("field_missing", 1), ProofCountData.Of("id_duplicate", 1)],
            Refusals = preflight.Refusals,
            OptionProblems = [],
            Profile = ProofProfilePins.ID,
            MaxHeartbeats = 400_000,
            HardCapSeconds = 90,
            PermittedAxioms = ["Quot.sound", "propext"],
            AllowNative = false,
            Confirm = ProofConfirm.All,
            ConfirmRate = 1,
            RecheckRate = 0.1,
            NominalCheckBoundSeconds = (3 + 2 * 3) * 90,
            Packages = 1,
            ItemsPerPackage = 3,
            Messages = [ProofPreflightReport.BOUND, Moves(3, 2), ProofPlanTraffic.FIGURES]
        };

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Is(expected), Is.True, preflight.ToString());
            Assert.That(preflight.Refusals.Select(refusal => (refusal.Row, refusal.Id, refusal.Code, refusal.Field, refusal.Line)),
                Is.EqualTo(new[] { (3, "b", "command_not_allowed", "solution", 2), (4, "a", "id_duplicate", "", 0), (6, "d", "field_missing", "", 0) }), "by the line of the set");
        });
    }

    [TestCase(0.0, 60L)]
    [TestCase(0.02, 3 * 60L)]
    public void TheNominalBoundHoldsTheReChecksTest(double rate, long bound)
    {
        Assert.That(Of(Item("a", ONE), new ProofCheckOptionsData { RecheckRate = rate }).NominalCheckBoundSeconds, Is.EqualTo(bound));
    }

    [Test]
    public void TheDefaultsAreStatedAsNumbersTest()
    {
        foreach (var options in new[] { null, new ProofCheckOptionsData() })
        {
            var preflight = Of(Item("a", ONE), options);

            Assert.Multiple(() =>
            {
                Assert.That(preflight.Runnable, Is.True);
                Assert.That((preflight.Profile, preflight.MaxHeartbeats, preflight.HardCapSeconds, preflight.NominalCheckBoundSeconds), Is.EqualTo((ProofProfilePins.ID, 200_000L, 60, 3 * 60L)),
                    "the item, and twice more as the sample checks it again");
                Assert.That(preflight.PermittedAxioms, Is.EqualTo(new[] { "Classical.choice", "Quot.sound", "propext" }));
                Assert.That((preflight.AllowNative, preflight.Confirm, preflight.ConfirmRate, preflight.RecheckRate), Is.EqualTo((false, ProofConfirm.All, 1.0, 0.02)));
            });
        }
    }

    [Test]
    public void ThePackagesAreTheRunsTest()
    {
        // 150 items of 70 keys, the first of which has 81: the keys have no part in the cut.
        var lines = Enumerable.Range(0, 150).Select(at => Item($"i{at}", $"theorem t{Math.Max(0, at - 80)} : True := sorry"));
        var preflight = Of(string.Join('\n', lines));

        Assert.That((preflight.Accepted, preflight.Challenges, preflight.Packages, preflight.ItemsPerPackage), Is.EqualTo((150, 70, 2, 75)));
    }

    [Test]
    public void ThePreflightOfASetIsTheSameEachTimeTest()
    {
        var set = string.Join('\n', Item("a", ONE), Item("b", TWO, "by\n  #eval 1"), Item("c", TWO));

        Assert.That(Of(set).Is(Of(set)), Is.True);
    }

    #endregion

    #region Option Tests

    [Test]
    public void OptionsOutOfRangeAreSaidByNameAndTheSetIsStillReadTest()
    {
        var preflight = Of(Item("a", ONE), new ProofCheckOptionsData { HardCapSeconds = 10_000, Profile = "mathlib-5", Confirm = (ProofConfirm)9, MaxHeartbeats = 300_000 });

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.False);
            Assert.That(preflight.OptionProblems, Has.Count.EqualTo(3).And.Some.Contain("'hard_cap_s'").And.Some.Contain("'confirm'").And.Some.EqualTo(ProofPlanOptions.PROFILE_PROBLEM));
            Assert.That((preflight.Accepted, preflight.HardCapSeconds, preflight.Confirm, preflight.MaxHeartbeats), Is.EqualTo((1, 60, ProofConfirm.All, 300_000L)), "each such option at its default, the others as given");
        });
    }

    [Test]
    public void APolicyOfAnAxiomTheProfileLacksDoesNotRunTest()
    {
        var preflight = Of(Item("a", ONE), new ProofCheckOptionsData { PermittedAxioms = ["propext", "my_axiom"] });

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.False);
            Assert.That(preflight.OptionProblems.Single(), Does.StartWith("'permitted_axioms' names 'my_axiom': the profile has no such axiom"));
            Assert.That(preflight.PermittedAxioms, Is.EqualTo(new[] { "my_axiom", "propext" }), "stated as given: it is in range");
        });
    }

    [Test]
    public void ANameThatPermitsNothingIsSaidAndTheRunStartsTest()
    {
        var preflight = Of(Item("a", ONE), new ProofCheckOptionsData { PermittedAxioms = ["propext", "sorryAx", "Lean.ofReduceBool"] });
        var native = Of(Item("a", ONE), new ProofCheckOptionsData { AllowNative = true });

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True);
            Assert.That(preflight.Messages.Take(2), Is.EqualTo(new[] { ProofPreflightReport.SORRY, ProofPreflightReport.NATIVE_NAMED }));
            Assert.That(native.Messages, Does.Contain(ProofPreflightReport.NATIVE_ALLOWED).And.Not.Contain(ProofPreflightReport.NATIVE_NAMED).And.Not.Contain(ProofPreflightReport.SORRY));
            Assert.That(Of(Item("a", ONE)).Messages, Is.EqualTo(new[] { ProofPreflightReport.BOUND, Moves(1, 1), ProofPlanTraffic.FIGURES }), "nothing of it without a reason");
        });
    }

    #endregion

    #region Set Tests

    [TestCase("")]
    [TestCase("\n  \n")]
    public void ASetWithoutARowDoesNotRunTest(string set)
    {
        var preflight = Of(set);

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.False);
            Assert.That((preflight.Rows, preflight.Challenges, preflight.Packages, preflight.ItemsPerPackage, preflight.NominalCheckBoundSeconds), Is.EqualTo((0, 0, 0, 0, 0L)));
            Assert.That(preflight.BytesRead, Is.EqualTo(set.Length));
            Assert.That(preflight.Messages, Is.EqualTo(new[] { ProofPreflightReport.EMPTY, ProofPreflightReport.BOUND }), "nothing is moved, so nothing is said about it");
        });
    }

    [Test]
    public void ASetWhoseEveryRowIsRefusedRunsAndSendsNothingTest()
    {
        var preflight = Of("{\n" + Item("a", "def x := 1"));

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True, "the results of such a run say why for each row");
            Assert.That((preflight.Rows, preflight.Accepted, preflight.Packages), Is.EqualTo((2, 0, 0)));
            Assert.That(preflight.Messages, Is.EqualTo(new[] { ProofPreflightReport.ALL_REFUSED, ProofPreflightReport.BOUND }));
        });
    }

    [Test]
    public void OnlyTheFirstHundredRefusalsAreInItTest()
    {
        var preflight = Of(string.Join('\n', Enumerable.Repeat("{", 130)));

        Assert.That(preflight.Refusals.Select(refusal => refusal.Row), Is.EqualTo(Enumerable.Range(1, ProofCheckPreflightData.MAX_REFUSALS)));
        Assert.That(preflight.RefusalCodes.Select(count => (count.Name, count.Count)), Is.EqualTo(new[] { ("row_malformed", 130) }));
    }

    [Test]
    public void ASetThatIsCutIsSaidToBeCutTest()
    {
        using (var writer = new StreamWriter(m_path))
        {
            for (var at = 0; at < ProofInputLimits.ITEMS + 10; at++)
                writer.Write("{\n");
        }

        var preflight = ProofPreflightReport.Of(m_path, null);

        Assert.That((preflight.Rows, preflight.BytesRead), Is.EqualTo((ProofInputLimits.ITEMS + 1, 2L * ProofInputLimits.ITEMS)), "the row behind the last one is refused, and what comes after it is not read");
        Assert.That(preflight.Messages, Is.EqualTo(new[] { ProofPreflightReport.ALL_REFUSED, ProofPreflightReport.TRUNCATED, ProofPreflightReport.BOUND }));
    }

    #endregion

    #region Tools

    private static string Item(string id, string challenge, string solution = "by trivial")
    {
        return ProofItemSets.Line(id, challenge: challenge, solution: solution);
    }

    private static string Moves(int items, int challenges)
    {
        return ProofPlanTraffic.Of(items, challenges, new ProofCheckOptionsData()).Describe();
    }

    private ProofCheckPreflightData Of(string set, ProofCheckOptionsData? options = null)
    {
        File.WriteAllText(m_path, set, new UTF8Encoding(false));
        return ProofPreflightReport.Of(m_path, options);
    }

    #endregion
}
