using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// What keeps a run from starting beyond the ranges of its options: another profile than the controller's,
/// and an axiom policy that names what the profile lacks. The names no policy hands to the exporter are no
/// problem, and neither is a policy of fewer axioms.
/// </summary>
[TestFixture]
public sealed class ProofPlanOptionsTests
{
    #region Constants

    private const string LACKING = "the profile has no such axiom, so no challenge could be exported under this policy and no accepted item confirmed";

    #endregion

    #region Profile Tests

    [TestCase("", true)]
    [TestCase(ProofProfilePins.ID, true)]
    [TestCase("lean-4.36.0-mathlib-FC4F59E5", false)]
    [TestCase("lean-4.35.0-mathlib-fc4f59e5", false)]
    public void AProfileIsTheControllersOrNoneTest(string profile, bool runs)
    {
        var problems = ProofPlanOptions.Problems(new ProofCheckOptionsData { Profile = profile });

        Assert.That(problems, Is.EqualTo(runs ? Array.Empty<string>() : [ProofPlanOptions.PROFILE_PROBLEM]));
        Assert.That(ProofPlanOptions.PROFILE_PROBLEM, Does.Contain(ProofProfilePins.ID).And.Not.Contain("4.35"), "it names what the controller has, never what was asked");
    }

    #endregion

    #region Axiom Tests

    [TestCase("")]
    [TestCase("propext")]
    [TestCase("propext Classical.choice Quot.sound")]
    [TestCase("propext sorryAx")]
    [TestCase("propext Lean.ofReduceBool Lean.trustCompiler")]
    [TestCase("foo._native.native_decide.ax_1_1")]
    public void APolicyOfWhatTheProfileHasOrTheExporterNeverSeesRunsTest(string axioms)
    {
        Assert.That(ProofPlanOptions.Problems(Policy(axioms)), Is.Empty);
        Assert.That(ProofPlanOptions.Problems(Policy(axioms, allowNative: true)), Is.Empty);
    }

    [TestCase("my_axiom", "'my_axiom'")]
    [TestCase("propext Classical.em", "'Classical.em'")]
    [TestCase("propExt", "'propExt'")]
    [TestCase("zeta beta propext beta", "'beta' and 1 more")]
    [TestCase("Foo.sorryAx", "'Foo.sorryAx'")]
    public void APolicyThatNamesWhatTheProfileLacksIsAProblemTest(string axioms, string names)
    {
        Assert.That(ProofPlanOptions.Problems(Policy(axioms)), Is.EqualTo(new[] { $"'permitted_axioms' names {names}: {LACKING}" }));
        Assert.That(ProofPlanOptions.Problems(Policy(axioms, allowNative: true)), Has.Count.EqualTo(1), "whether native axioms are allowed changes nothing about it");
    }

    [Test]
    public void AProblemShowsNoMoreOfANameThanItMayTest()
    {
        // The 64th unit is the first half of a letter outside the basic plane: it goes whole or not at all.
        var letter = char.ConvertFromUtf32(0x1D538);
        var problem = ProofPlanOptions.Problems(Policy(new string('a', 63) + letter + new string('b', 20))).Single();

        Assert.That(problem, Does.StartWith($"'permitted_axioms' names '{new string('a', 63)}...': "));
        Assert.That(ProofPlanOptions.Problems(Policy(new string('a', 64))).Single(), Does.StartWith($"'permitted_axioms' names '{new string('a', 64)}': "));
    }

    [Test]
    public void ThePinnedAxiomsAreTheStandardOnesAndTheOneNoPolicyPermitsTest()
    {
        Assert.That(ProofProfilePins.Axioms, Is.EquivalentTo(ProofAxioms.STANDARD.Append(ProofAxioms.SORRY)));
    }

    #endregion

    #region Range Tests

    [Test]
    public void EveryProblemIsSaidAtOnceTest()
    {
        var problems = ProofPlanOptions.Problems(new ProofCheckOptionsData { HardCapSeconds = 601, Profile = "other", PermittedAxioms = ["other"], RecheckRate = double.NaN });

        Assert.That(problems, Has.Count.EqualTo(4));
        Assert.That(problems[0], Does.Contain("'hard_cap_s'"));
        Assert.That(problems[1], Does.Contain("'recheck_rate'"));
        Assert.That(problems[2], Is.EqualTo(ProofPlanOptions.PROFILE_PROBLEM));
        Assert.That(problems[3], Does.Contain("'other'"));
    }

    [Test]
    public void APolicyThatIsNoListOfNamesIsSaidOnceTest()
    {
        // Out of range the list is read as the default: its entries are not looked up in the profile as well.
        Assert.That(ProofPlanOptions.Problems(new ProofCheckOptionsData { PermittedAxioms = ["no name", "other"] }), Is.EqualTo(new[] { ProofAxiomPolicyRules.PROBLEM }));
        Assert.That(ProofPlanOptions.Problems(new ProofCheckOptionsData { PermittedAxioms = null! }), Is.EqualTo(new[] { ProofAxiomPolicyRules.PROBLEM }));
    }

    #endregion

    #region Tools

    private static ProofCheckOptionsData Policy(string axioms, bool allowNative = false)
    {
        return new ProofCheckOptionsData { PermittedAxioms = [.. axioms.Split(' ', StringSplitOptions.RemoveEmptyEntries)], AllowNative = allowNative };
    }

    #endregion
}
