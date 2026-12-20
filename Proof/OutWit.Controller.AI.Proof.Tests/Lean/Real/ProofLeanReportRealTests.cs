using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The Lean side of the report's contract: items written for these tests, run through the
/// profile's Lean with the controller's module, each with the verdict its shape gives, and the
/// report Lean wrote read by the .NET reader member for member (the version of Lean, the
/// heartbeats of both parts, the axioms with the native ones named). What a solution says on its
/// own lines is never taken for the report. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.FRESH)]
[NonParallelizable]
public sealed class ProofLeanReportRealTests
{
    #region Constants

    private const string LEAN = "4.36.0";

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_setup = ProofLeanData.WithPrelude(ProofLeanData.RequireProfile(), out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
    }

    #endregion

    #region Tests

    [Test]
    public void AnAcceptedItemsReportIsReadMemberForMemberTest()
    {
        var result = Check("theorem wit_report_add (n : Nat) : n + 0 = n := by sorry", "by simp");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Completed));
            Assert.That(result.Lean, Does.StartWith(LEAN));
            Assert.That(result.SolutionHeartbeats, Is.GreaterThan(0));
            Assert.That(result.ChallengeHeartbeats, Is.GreaterThan(0));
            Assert.That(result.Axioms, Is.SubsetOf(ProofLeanItem.STANDARD_AXIOMS));
            Assert.That(result.ValueHash, Is.Not.Null.And.Not.Zero);
        });
    }

    [Test]
    public void ANativeEvaluationIsRefusedAndNamedNativeTest()
    {
        var result = Check("theorem wit_report_native : 2 ^ 20 % 7 = 4 := by sorry", "by native_decide");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.AxiomsRefused));
            Assert.That(result.AxiomClass, Is.EqualTo(ProofCheckAxiomClass.Native));
            Assert.That(result.RefusedAxioms, Is.Not.Empty);
        });
    }

    [Test]
    public void AnotherStatementUnderTheNameIsAMismatchTest()
    {
        var result = Check("theorem wit_report_other (n : Nat) : n + 0 = n := by sorry", "theorem wit_report_other (n : Nat) : 0 + n = n := by simp");

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.StatementMismatch));
    }

    [Test]
    public void ASorryIsIncompleteTest()
    {
        var result = Check("theorem wit_report_sorry (n : Nat) : n + 0 = n := by sorry", "by sorry");

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Incomplete));
    }

    [Test]
    public void AFailingTacticIsRejectedTest()
    {
        var result = Check("theorem wit_report_false (n : Nat) : n + 1 = n := by sorry", "by omega");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(result.SolutionErrors, Is.GreaterThan(0));
            Assert.That(result.FirstError, Is.Not.Empty);
        });
    }

    [Test]
    public void AChallengeThatDoesNotElaborateIsAChallengeErrorTest()
    {
        var result = Check("theorem wit_report_unknown (n : Nat) : wit_no_such_function n = n := by sorry", "by simp");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.ChallengeError));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.UnknownIdentifier));
        });
    }

    [Test]
    public void WhatASolutionSaysIsNotTakenForTheReportTest()
    {
        // A solution can say any text without a brace (the layer refuses braces in strings):
        // here the report's own form name. It stands on the solution's lines, and is not read.
        var result = Check("theorem wit_report_trace (n : Nat) : n + 0 = n := by sorry", "by\n  trace \"witproof-report/1 accepted\"\n  simp");

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.None));
        });
    }

    #endregion

    #region Tools

    private ProofCheckResult Check(string challengeText, string solutionText)
    {
        var challenge = ProofLangSanitizer.Challenge(challengeText);
        Assert.That(challenge.IsAccepted, Is.True, "the challenge passes the layer");
        var solution = ProofLangSanitizer.Solution(challenge.Value!, solutionText);
        Assert.That(solution.IsAccepted, Is.True, "the solution passes the layer");

        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        var item = new ProofLeanItem
        {
            Folder = Path.Combine(ProofLeanData.Work(), "report", challenge.Value!.Name),
            Assembly = ProofLangAssembler.Assemble(header, solution.Value!),
            ImportLines = 2,
            HardCap = ProofLeanData.HardCap()
        };

        var result = ProofLeanRun.Check(m_setup, item, admission: ProofLeanData.Admission());
        TestContext.Out.WriteLine($"{challenge.Value.Name}: {ProofCheckWords.Of(result.Verdict)}, {ProofCheckWords.Of(result.Execution)}, {result.Cause}, "
            + $"axioms [{string.Join(", ", result.Axioms)}], heartbeats {result.ChallengeHeartbeats} and {result.SolutionHeartbeats}, Lean {result.Lean}, "
            + $"{result.Seconds:F1} s, {result.PeakMemory >> 20} MiB; first error: {result.FirstError.ReplaceLineEndings(" ")}");
        return result;
    }

    #endregion
}
