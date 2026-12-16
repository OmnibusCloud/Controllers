using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofLeanFixtures;

namespace OutWit.Controller.AI.Proof.Tests.Check;

/// <summary>
/// The verdict of one item's run through Lean, from fixed lines of <c>lean --json</c> and fixed
/// endings of its process: every verdict and every execution of a row, the place of a message
/// deciding which part it is about, and the report taken only from its own place with the run's
/// nonce, once.
/// </summary>
[TestFixture]
public sealed class ProofCheckClassifierTests
{
    #region Verdict Tests

    [Test]
    public void AReportWithoutErrorsIsAcceptedTest()
    {
        var result = Classify(Exited(0), SorryWarning(), Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Completed));
            Assert.That(result.SolutionHeartbeats, Is.EqualTo(45678));
            Assert.That(result.ChallengeHeartbeats, Is.EqualTo(1200));
            Assert.That(result.ValueHash, Is.EqualTo(ulong.MaxValue));
            Assert.That(result.Axioms, Is.EqualTo(new[] { "propext" }));
            Assert.That(result.Lean, Is.EqualTo("4.36.0"));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.None));
        });
    }

    [Test]
    public void AnErrorInTheSolutionIsRejectedWithItsFirstErrorTest()
    {
        var result = Classify(Exited(1), Error(SOLUTION_LINE + 1, "unsolved goals\nn : Nat\n|- n + 0 = n"), Error(SOLUTION_LINE, "linarith failed"), Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.UnsolvedGoals));
            Assert.That(result.FirstError, Does.StartWith("unsolved goals"));
            Assert.That(result.SolutionErrors, Is.EqualTo(2));
            Assert.That(result.ChallengeErrors, Is.Zero);
        });
    }

    [Test]
    public void TheBudgetSentenceAmongTheSolutionsErrorsIsBudgetTest()
    {
        var result = Classify(Exited(1), Error(SOLUTION_LINE, "(deterministic) timeout at `whnf`, maximum number of heartbeats (200000) has been reached"), Report());

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Budget));
    }

    [Test]
    public void SorryAmongTheAxiomsIsIncompleteTest()
    {
        var result = Classify(Exited(0), Report(members => members["axioms"] = new[] { "propext", "sorryAx" }));

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Incomplete));
    }

    [Test]
    public void AnAxiomOfTheTextsOwnIsRefusedAsCustomTest()
    {
        var result = Classify(Exited(0), Report(members => members["axioms"] = new[] { "propext", "my_axiom" }));

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.AxiomsRefused));
            Assert.That(result.AxiomClass, Is.EqualTo(ProofCheckAxiomClass.Custom));
            Assert.That(result.RefusedAxioms, Is.EqualTo(new[] { "my_axiom" }));
        });
    }

    [Test]
    public void AxiomsANativeEvaluationLeftAreRefusedAsNativeTest()
    {
        const string NATIVE = "add_zero_eq._native.native_decide.ax_1_1";
        var result = Classify(Exited(0), Report(members =>
        {
            members["axioms"] = new[] { "propext", NATIVE, "Lean.ofReduceBool" };
            members["native_axioms"] = new[] { NATIVE, "Lean.ofReduceBool" };
        }));

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.AxiomsRefused));
            Assert.That(result.AxiomClass, Is.EqualTo(ProofCheckAxiomClass.Native));
        });
    }

    [Test]
    public void ANativeAxiomBesideACustomOneIsCustomTest()
    {
        var result = Classify(Exited(0), Report(members =>
        {
            members["axioms"] = new[] { "Lean.ofReduceBool", "my_axiom" };
            members["native_axioms"] = new[] { "Lean.ofReduceBool" };
        }));

        Assert.That(result.AxiomClass, Is.EqualTo(ProofCheckAxiomClass.Custom));
    }

    [Test]
    public void AnotherTypeIsAStatementMismatchTest()
    {
        var result = Classify(Exited(0), Report(members => members["same_type"] = false));

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.StatementMismatch));
    }

    [Test]
    public void ADefinitionInPlaceOfATheoremIsAStatementMismatchTest()
    {
        var result = Classify(Exited(0), Report(members => members["kind"] = "definition"));

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.StatementMismatch));
    }

    [Test]
    public void NoConstantOfTheNameIsRejectedTest()
    {
        var result = Classify(Exited(0), Report(members => members["kind"] = "missing"));

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
    }

    [Test]
    public void AnErrorInTheChallengeIsAChallengeErrorTest()
    {
        var result = Classify(Exited(1), Error(CHALLENGE_LINE, "unknown identifier 'Real.logb'"), Error(SOLUTION_LINE, "unknown identifier 'Real.logb'"), Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.ChallengeError));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.UnknownIdentifier));
            Assert.That(result.ChallengeErrors, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnErrorOnTheItemsOpenLineIsAChallengeErrorTest()
    {
        var result = Classify(Exited(1), Error(OPEN_LINE, "unknown namespace 'Nat'"), Report());

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.ChallengeError));
    }

    [Test]
    public void AChallengeThatDeclaredNothingIsAChallengeErrorTest()
    {
        var result = Classify(Exited(0), Report(members => members["challenge_kind"] = "missing"));

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.ChallengeError));
    }

    [Test]
    public void WithoutAReportTheSolutionsErrorsStillDecideTest()
    {
        var result = Classify(Exited(1), Error(SOLUTION_LINE, "type mismatch"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(result.ErrorKind, Is.EqualTo(ProofCheckErrorKind.TypeMismatch));
            Assert.That(result.SolutionHeartbeats, Is.Null);
        });
    }

    #endregion

    #region Execution Tests

    [TestCase(nameof(ProofProcessEnding.TimedOut), nameof(ProofCheckExecution.Timeout))]
    [TestCase(nameof(ProofProcessEnding.Silent), nameof(ProofCheckExecution.Timeout))]
    [TestCase(nameof(ProofProcessEnding.MemoryCapped), nameof(ProofCheckExecution.MemoryCap))]
    [TestCase(nameof(ProofProcessEnding.Cancelled), nameof(ProofCheckExecution.Cancelled))]
    [TestCase(nameof(ProofProcessEnding.Signaled), nameof(ProofCheckExecution.Crashed))]
    [TestCase(nameof(ProofProcessEnding.NotStarted), nameof(ProofCheckExecution.Crashed))]
    public void ACapACancelOrACrashIsAnExecutionAndNeverAVerdictTest(string ending, string execution)
    {
        // Lean had said everything an accepted item says: the ending decides all the same.
        var result = Classify(Ended(Enum.Parse<ProofProcessEnding>(ending)), SorryWarning(), Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(Enum.Parse<ProofCheckExecution>(execution)));
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Undetermined));
        });
    }

    [TestCase(2)]
    [TestCase(134)]
    [TestCase(-1073741571)]
    public void AnExitCodeLeanDoesNotGiveForATextIsACrashTest(int code)
    {
        var result = Classify(Exited(code), Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Crashed));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ExitUnexpected));
        });
    }

    [Test]
    public void AnExitCodeThatDoesNotFitTheErrorsIsACrashTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Classify(Exited(1), Report()).Cause, Is.EqualTo(ProofCheckCause.ExitUnexpected), "an error code without an error");
            Assert.That(Classify(Exited(0), Error(SOLUTION_LINE, "linarith failed"), Report()).Cause, Is.EqualTo(ProofCheckCause.ExitUnexpected), "an error without an error code");
        });
    }

    [Test]
    public void ALineThatOpensAnObjectAndIsNoMessageLeavesNoVerdictTest()
    {
        var result = Classify(Exited(0), "{\"severity\":\"information\"", Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Crashed));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.OutputUnreadable));
        });
    }

    [Test]
    public void ALineThatOpensNoObjectIsIgnoredTest()
    {
        var result = Classify(Exited(0), "something a proof printed", Report());

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
    }

    [TestCase(nameof(ProofProcessEnding.TimedOut), nameof(ProofCheckCause.None))]
    [TestCase(nameof(ProofProcessEnding.Silent), nameof(ProofCheckCause.ProfileNotLoaded))]
    public void ACapThatPassedBeforeTheImportEndedIsTheMachinesTest(string ending, string cause)
    {
        Assert.That(Classify(Ended(Enum.Parse<ProofProcessEnding>(ending))).Cause, Is.EqualTo(Enum.Parse<ProofCheckCause>(cause)));
    }

    [Test]
    public void AnErrorOnAnImportLineWithoutAReportMeansTheProfileDidNotLoadTest()
    {
        var result = Classify(Exited(1), Error(1, "unknown module prefix 'Mathlib'"), Error(SOLUTION_LINE, "unknown identifier 'simp'"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Crashed));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ProfileNotLoaded));
        });
    }

    [Test]
    public void NoReportAndNoErrorLeavesNoVerdictTest()
    {
        var result = Classify(Exited(0), SorryWarning());

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofCheckExecution.Crashed));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ReportMissing));
        });
    }

    #endregion

    #region Report Tests

    [Test]
    public void AReportOfAnotherNonceIsNoReportOfThisRunTest()
    {
        var result = Classify(Exited(0), Report(members => members["nonce"] = "fedcba9876543210fedcba9876543210"));

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Undetermined));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ReportInvalid));
        });
    }

    [Test]
    public void ATextOfAnotherFormAtTheReportsPlaceLeavesNoVerdictTest()
    {
        var result = Classify(Exited(0), Message("information", REPORT_LINE, 0, "accepted"));

        Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ReportInvalid));
    }

    [Test]
    public void TwoMessagesAtTheReportsPlaceLeaveNoVerdictTest()
    {
        var result = Classify(Exited(0), Report(), Report());

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Undetermined));
            Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ReportDuplicated));
        });
    }

    [Test]
    public void AReportASolutionPrintsOnItsOwnLinesIsNotTakenTest()
    {
        // What a solution can say (a trace of a crafted string) stands on the solution's lines: a
        // report that claims acceptance there, even with the right nonce, is not the report.
        var forged = Message("information", SOLUTION_LINE, 2, ReportText());
        var result = Classify(Exited(1), forged, Error(SOLUTION_LINE + 1, "linarith failed"), Report(members => members["axioms"] = new[] { "sorryAx" }));

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
    }

    [Test]
    public void AReportInAnotherColumnOfTheReportsLineIsNotTakenTest()
    {
        var result = Classify(Exited(0), Message("information", REPORT_LINE, 3, ReportText()));

        Assert.That(result.Cause, Is.EqualTo(ProofCheckCause.ReportMissing));
    }

    #endregion

    #region Place Tests

    [Test]
    public void EveryLineOfTheTextStandsInItsPartTest()
    {
        var item = Item();
        var parts = Enumerable.Range(0, 15).Select(line => ProofCheckClassifier.Place(item, line)).ToArray();

        Assert.That(parts, Is.EqualTo(new[]
        {
            ProofCheckPart.Outside,
            ProofCheckPart.Imports, ProofCheckPart.Imports,
            ProofCheckPart.Item, ProofCheckPart.Item,
            ProofCheckPart.Challenge, ProofCheckPart.Challenge, ProofCheckPart.Challenge, ProofCheckPart.Challenge,
            ProofCheckPart.Solution, ProofCheckPart.Solution, ProofCheckPart.Solution, ProofCheckPart.Solution,
            ProofCheckPart.Report,
            ProofCheckPart.Outside
        }));
    }

    [Test]
    public void TheFixturesLinesAreTheAssembledTextsTest()
    {
        var lines = Item().Assembly.Text.Split('\n');

        Assert.Multiple(() =>
        {
            Assert.That(lines[OPEN_LINE - 1], Is.EqualTo("open Nat"));
            Assert.That(lines[CHALLENGE_LINE - 1], Is.EqualTo(CHALLENGE));
            Assert.That(lines[SOLUTION_LINE - 1], Is.EqualTo("by"));
            Assert.That(lines[REPORT_LINE - 1], Does.StartWith("#wit_proof_report "));
        });
    }

    #endregion

    #region Tools

    private static ProofCheckResult Classify(ProofProcessResult process, params string[] lines)
    {
        return ProofCheckClassifier.Classify(Item(), process, Read(lines), NONCE);
    }

    #endregion
}
