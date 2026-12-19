using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// The drills of a confirmation, on Lean itself: a candidate's export and its challenge's, honest
/// and made wrong, confirmed by the controller's code with the inputs held to their records. Only
/// a valid export of the statement under the policy is ever <c>confirmed</c>; every other pair ends
/// refused with the comparator's reason, refused as input before the comparator runs, or without an
/// answer. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofConfirmGoldenTests.DRILLS)]
[NonParallelizable]
public sealed class ProofConfirmDrillTests
{
    #region Constants

    private const string THEOREM = ProofConfirmDrillSet.THEOREM;

    #endregion

    #region Fields

    private ProofConfirmDrillSet m_set = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_set = ProofConfirmDrillSet.Require();
    }

    #endregion

    #region Confirmed Tests

    [Test]
    public void AProofsOwnExportIsConfirmedTest()
    {
        var result = Run("own", ProofConfirmDrillSet.Of(m_set.Proof));

        Assert.That((result.Result, result.Outcome, result.Execution), Is.EqualTo((ProofRunWords.CONFIRMED, ProofResultWords.ACCEPTED, ProofResultWords.COMPLETED)), result.Message);
    }

    [Test]
    public void AnotherValidProofInPlaceOfTheItemsOwnIsConfirmedForAConfirmationJudgesTheArtifactTest()
    {
        // A checker that returned another valid export of the same statement: a confirmation judges
        // the returned export against the challenge, not its making from the submitted text.
        var result = Run("artifact", ProofConfirmDrillSet.Of(m_set.OtherProof));

        Assert.Multiple(() =>
        {
            Assert.That(m_set.OtherProof.Sha256, Is.Not.EqualTo(m_set.Proof.Sha256), "another proof, another export");
            Assert.That(result.Result, Is.EqualTo(ProofRunWords.CONFIRMED), result.Message);
        });
    }

    [Test]
    public void AProofOfAStatementWithAPatternIsConfirmedAndAnotherPatternIsNotTest()
    {
        // Lean makes a constant of a pattern, named after the declaration it first met it in: the
        // challenge is elaborated alone in the context a solution has, so both name the same one.
        var proof = ProofConfirmDrillSet.Of(m_set.Pattern);

        var own = ProofConfirmRun.Run(m_set.Setup, m_set.Request("pattern", proof, m_set.PatternChallenge, ProofConfirmPolicy.STANDARD, ProofConfirmDrillSet.PATTERN_THEOREM));
        var other = ProofConfirmRun.Run(m_set.Setup, m_set.Request("other-pattern", proof, m_set.OtherPattern, ProofConfirmPolicy.STANDARD, ProofConfirmDrillSet.PATTERN_THEOREM));

        Assert.That(own.Result, Is.EqualTo(ProofRunWords.CONFIRMED), own.Message);
        AssertRefused(other, ProofResultWords.STATEMENT_MISMATCH);
    }

    #endregion

    #region Refused Tests

    [Test]
    public void AChangedStatementIsRefusedAsAStatementMismatchTest()
    {
        var result = ProofConfirmRun.Run(m_set.Setup, m_set.Request("statement", ProofConfirmDrillSet.Of(m_set.Proof), m_set.Changed, ProofConfirmPolicy.STANDARD));

        AssertRefused(result, ProofResultWords.STATEMENT_MISMATCH);
    }

    [Test]
    public void AnotherDefinitionUnderAPrimitivesNameIsRefusedAsAStatementMismatchTest()
    {
        var result = Run("constant", m_set.Wrong("constant-confirm", export => ProofConfirmMutation.OtherHints(export, "Nat.add")));

        AssertRefused(result, ProofResultWords.STATEMENT_MISMATCH);
    }

    [Test]
    public void AnAxiomOutsideThePolicyIsRefusedAsAxiomsRefusedTest()
    {
        var result = ProofConfirmRun.Run(m_set.Setup, m_set.Request("axiom", ProofConfirmDrillSet.Of(m_set.Proof), m_set.Narrow, ProofConfirmDrillSet.NARROW));

        AssertRefused(result, ProofResultWords.AXIOMS_REFUSED);
    }

    [Test]
    public void AProofByANativeEvaluationIsNeverConfirmedAlsoWhenTheJobAllowsItTest()
    {
        // The policy a job would state that allows native evaluations and names the axiom too.
        var named = ProofConfirmPolicy.Of([.. ProofAxioms.STANDARD, .. m_set.NativeAxioms, "Lean.ofReduceBool"], allowNative: true);

        var result = ProofConfirmRun.Run(m_set.Setup, m_set.Request("native", ProofConfirmDrillSet.Of(m_set.Native), m_set.NativeChallenge, named, ProofConfirmDrillSet.NATIVE_THEOREM));

        TestContext.Out.WriteLine($"the native axioms: {string.Join(", ", m_set.NativeAxioms)}; the comparator: {result.Message}");
        Assert.That(m_set.NativeAxioms, Is.Not.Empty.And.All.Matches<string>(ProofAxioms.IsNative));
        AssertRefused(result, ProofResultWords.AXIOMS_REFUSED);
    }

    [Test]
    public void AProofOfAnotherTypeIsRefusedAsKernelRejectedTest()
    {
        var result = Run("kernel", m_set.Wrong("kernel-confirm", export => ProofConfirmMutation.ProofIsItsStatement(export, THEOREM)));

        AssertRefused(result, ProofResultWords.KERNEL_REJECTED);
    }

    #endregion

    #region Input Tests

    [Test]
    public void ACutExportIsRefusedAsInputTest()
    {
        var cut = m_set.Wrong("cut-confirm", ProofConfirmMutation.Cut);

        var stated = Run("cut-stated", new ProofConfirmExport { Path = cut.Path, Sha256 = m_set.Proof.Sha256, Bytes = m_set.Proof.Bytes });
        var own = Run("cut-own", cut);

        Assert.Multiple(() =>
        {
            AssertInput(stated, ProofRunRefusals.EXPORT_SIZE_MISMATCH, "its row states the whole export");
            AssertInput(own, ProofExportCodes.JSON_INVALID, "its row states the cut bytes: the pre-check refuses them");
        });
    }

    [Test]
    public void AnExportWithoutTheTheoremAsATheoremIsRefusedAsInputTest()
    {
        var missing = Run("missing", m_set.Wrong("missing-confirm", export => ProofConfirmMutation.Without(export, THEOREM)));
        var axiom = Run("kind", m_set.Wrong("kind-confirm", export => ProofConfirmMutation.TheoremIsAnAxiom(export, THEOREM)));

        Assert.Multiple(() =>
        {
            AssertInput(missing, ProofExportCodes.THEOREM_MISSING, "the theorem's line left out");
            AssertInput(axiom, ProofExportCodes.THEOREM_MISSING, "the theorem declared as an axiom");
        });
    }

    [Test]
    public void AChallengesExportOfAnotherPolicyIsRefusedAsInputTest()
    {
        var proof = ProofConfirmDrillSet.Of(m_set.Proof);

        var wider = ProofConfirmRun.Run(m_set.Setup, m_set.Request("policy-wide", proof, m_set.Standard, ProofConfirmDrillSet.WIDE));
        var narrower = ProofConfirmRun.Run(m_set.Setup, m_set.Request("policy-narrow", proof, m_set.Narrow, ProofConfirmPolicy.STANDARD));

        Assert.Multiple(() =>
        {
            AssertInput(wider, ProofResultWords.PACKAGE_MISMATCH, "the confirmation's policy names an axiom more");
            AssertInput(narrower, ProofResultWords.PACKAGE_MISMATCH, "the challenge's export lacks an axiom of the confirmation's policy");
        });
    }

    #endregion

    #region No Answer Tests

    [TestCase("Classical.em", ProofRunWords.REFUSED, ProofResultWords.KERNEL_REJECTED, Description = "a constant only the proof uses, which no exporter leaves out")]
    [TestCase("Or", ProofRunWords.REFUSED, ProofResultWords.STATEMENT_MISMATCH, Description = "a constant the statement uses")]
    public void AnExportThatLacksAConstantItUsesIsNeverConfirmedTest(string constant, string expected, string outcome)
    {
        var result = Run("without-" + constant, m_set.Wrong("without-" + constant, export => ProofConfirmMutation.Without(export, constant)));

        TestContext.Out.WriteLine($"without {constant}: refusal '{result.Refusal}', {result.Execution}, {result.Outcome}: {result.Message}");
        Assert.That((result.Result, result.Outcome), Is.EqualTo((expected, outcome)), result.Message);
    }

    [Test]
    public void AWallClockCapEndsTheComparatorWithoutAnAnswerTest()
    {
        var request = m_set.Request("cap", ProofConfirmDrillSet.Of(m_set.Proof), m_set.Standard, ProofConfirmPolicy.STANDARD, wallCap: TimeSpan.FromMilliseconds(1));

        var result = ProofConfirmRun.Run(m_set.Setup, request);

        Assert.That((result.Execution, result.Outcome, result.Result), Is.EqualTo((ProofResultWords.TIMEOUT, ProofResultWords.UNDETERMINED, "")), result.Message);
    }

    [Test]
    public void WithoutTheToolsItAsksForTheComparatorIsUnsupportedTest()
    {
        var bare = new ProofLeanSetup { Root = m_set.Setup.Root };

        var result = ProofConfirmRun.Run(bare, m_set.Request("tools", ProofConfirmDrillSet.Of(m_set.Proof), m_set.Standard, ProofConfirmPolicy.STANDARD));

        Assert.That((result.Execution, result.Outcome, result.Result), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, "")), result.Message);
    }

    #endregion

    #region Challenge Export Tests

    [Test]
    public void TwoPoliciesGiveTwoChallengeExportsAndOnePolicyOneTest()
    {
        TestContext.Out.WriteLine($"the challenge's exports: standard {m_set.Standard.Export!.Bytes} bytes, without choice {m_set.Narrow.Export!.Bytes} bytes");

        Assert.Multiple(() =>
        {
            Assert.That(m_set.Policies, Has.Count.EqualTo(2), "three requests of one challenge under two policies: two exports");
            Assert.That(m_set.Narrow.Export.Sha256, Is.Not.EqualTo(m_set.Standard.Export.Sha256));
            Assert.That(m_set.Narrow.Key, Is.EqualTo(m_set.Standard.Key), "one challenge key");
        });
    }

    [Test]
    public void APolicyThatNamesAnAxiomTheProfileLacksHasNoChallengeExportTest()
    {
        var result = m_set.Under(ProofConfirmDrillSet.WIDE, "wide");

        TestContext.Out.WriteLine($"a policy that names an axiom the profile lacks: {result.Export?.Outcome}: {result.Export?.Reason}");
        Assert.That(result.Export?.Outcome, Is.EqualTo(ProofLeanExportOutcome.Failed), "the exporter finds no such constant, so there is nothing to confirm against");
    }

    #endregion

    #region Tools

    /// <summary>A candidate's export confirmed against the standard challenge export under the standard policy.</summary>
    private ProofConfirmResult Run(string name, ProofConfirmExport solution)
    {
        return ProofConfirmRun.Run(m_set.Setup, m_set.Request(name, solution, m_set.Standard, ProofConfirmPolicy.STANDARD));
    }

    private static void AssertRefused(ProofConfirmResult result, string code)
    {
        Assert.That((result.Refusal, result.Result, result.Code), Is.EqualTo(("", ProofRunWords.REFUSED, code)), result.Message);
    }

    private static void AssertInput(ProofConfirmResult result, string code, string why)
    {
        Assert.That((result.Refusal, result.Execution, result.Result), Is.EqualTo((code, ProofResultWords.NONE, "")), $"{why}: {result.Message}");
    }

    #endregion
}
