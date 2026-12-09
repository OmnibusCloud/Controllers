using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The certificate's settlement in the cells of its matrix: what <c>compare</c>, <c>kernel</c>
/// and the fast stage settle, and what the certificate comes to, each cell by name with its
/// expectation written out. Every other step settles on two bound
/// copies, so a cell shows its own rule alone.
/// </summary>
[TestFixture]
public sealed class ProofCertificateMatrixTests
{
    #region Sources

    private static IEnumerable<TestCaseData> Cells()
    {
        yield return Cell("compare accepted, kernel accepted, fast not requested", Full(Accept("compare"), Accept("kernel")),
            "accepted", "completed", "complete", "", "");
        yield return Cell("compare accepted, kernel accepted, fast accepted", Both(Accept("fast"), Accept("compare"), Accept("kernel")),
            "accepted", "completed", "complete", "", "");
        yield return Cell("compare accepted, kernel failed to complete", Full(Accept("compare"), Fail("kernel", "timeout")),
            "accepted", "timeout", "partial", "one_kernel", "cap_on_passed_export");
        yield return Cell("compare accepted, kernel rejected", Full(Accept("compare"), Reject("kernel", "kernel_rejected")),
            "kernel_rejected", "completed", "complete", "", "kernels_disagree");
        yield return Cell("compare kernel rejected, kernel accepted", Full(Reject("compare", "kernel_rejected"), Accept("kernel")),
            "undetermined", "completed", "complete", "", "kernels_disagree");
        yield return Cell("compare kernel rejected, kernel unavailable", Full(Reject("compare", "kernel_rejected"), Fail("kernel", "unavailable")),
            "kernel_rejected", "unavailable", "complete", "", "");
        yield return Cell("the statement check refused the statement", Checked(Reject("statement_check", "statement_mismatch"), "full"),
            "statement_mismatch", "completed", "complete", "", "");
        yield return Cell("the statement check refused an axiom, fast only", Checked(Reject("statement_check", "axioms_refused"), "fast"),
            "axioms_refused", "completed", "complete", "", "");
        yield return Cell("fast accepted, the statement check passed", Checked(Accept("statement_check"), "fast", Accept("fast")),
            "accepted", "completed", "partial", "fast_only", "");
        yield return Cell("fast accepted, the statement check did not complete", Checked(Fail("statement_check", "crashed"), "fast", Accept("fast")),
            "undetermined", "crashed", "complete", "", "");
        yield return Cell("the statement check passed, compare refused the statement", Checked(Accept("statement_check"), "full", null, Reject("compare", "statement_mismatch"), Accept("kernel")),
            "statement_mismatch", "completed", "complete", "", "statement_checks_disagree");
        yield return Cell("the statement check did not complete beside the full stage", Checked(Fail("statement_check", "unsupported"), "full", null, Accept("compare"), Accept("kernel")),
            "accepted", "completed", "complete", "", "");
        yield return Cell("compare statement mismatch, kernel accepted", Full(Reject("compare", "statement_mismatch"), Accept("kernel")),
            "statement_mismatch", "completed", "complete", "", "");
        yield return Cell("compare statement mismatch, kernel unavailable", Full(Reject("compare", "statement_mismatch"), Fail("kernel", "unavailable")),
            "statement_mismatch", "unavailable", "complete", "", "");
        yield return Cell("compare axioms refused, kernel accepted", Full(Reject("compare", "axioms_refused"), Accept("kernel")),
            "axioms_refused", "completed", "complete", "", "");
        yield return Cell("compare axioms refused, kernel unavailable", Full(Reject("compare", "axioms_refused"), Fail("kernel", "unavailable")),
            "axioms_refused", "unavailable", "complete", "", "");
        yield return Cell("compare failed to complete, kernel accepted", Full(Fail("compare", "unavailable"), Accept("kernel")),
            "undetermined", "unavailable", "complete", "", "");
        yield return Cell("compare accepted, kernel disputed", Full(Accept("compare"), Dispute("kernel")),
            "undetermined", "completed", "disputed", "", "disputed");
        yield return Cell("compare accepted, kernel accepted, fast failed to complete", Both(Fail("fast", "timeout"), Accept("compare"), Accept("kernel")),
            "accepted", "timeout", "partial", "fast_incomplete", "");
        yield return Cell("compare accepted, kernel accepted, fast rejected", Both(Reject("fast", "kernel_rejected"), Accept("compare"), Accept("kernel")),
            "undetermined", "completed", "complete", "", "stages_disagree");
        yield return Cell("compare and kernel rejected, fast accepted", Both(Accept("fast"), Reject("compare", "kernel_rejected"), Reject("kernel", "kernel_rejected")),
            "kernel_rejected", "completed", "complete", "", "stages_disagree");
        yield return Cell("compare statement mismatch, kernel disputed", Full(Reject("compare", "statement_mismatch"), Dispute("kernel")),
            "statement_mismatch", "completed", "complete", "", "disputed");
        yield return Cell("compare axioms refused, kernel disputed", Full(Reject("compare", "axioms_refused"), Dispute("kernel")),
            "axioms_refused", "completed", "complete", "", "disputed");
    }

    #endregion

    #region Matrix Tests

    [TestCaseSource(nameof(Cells))]
    public void ACellOfTheMatrixSettlesAsTheContractSaysTest(ProofCertificateStateData state, string outcome, string execution, string assurance, string reasons, string alarms)
    {
        var settled = ProofCertificateSettlement.Settle(state);

        Assert.Multiple(() =>
        {
            Assert.That(settled.Outcome, Is.EqualTo(outcome), "outcome");
            Assert.That(settled.Execution, Is.EqualTo(execution), "execution");
            Assert.That(settled.Assurance, Is.EqualTo(assurance), "assurance");
            Assert.That(string.Join(" ", settled.AssuranceReasons), Is.EqualTo(reasons), "reasons");
            Assert.That(string.Join(" ", settled.Alarms), Is.EqualTo(alarms), "alarms");
            Assert.That(ProofSettlementAssert.Differences(settled, ProofCertificateExpectations.Of(state).Expected), Is.Empty, "the contract's table says the same");
        });
    }

    [Test]
    public void ACompareRefusalOverAKernelDisputeRecordsTheDisputeTest()
    {
        var settled = ProofCertificateSettlement.Settle(Full(Reject("compare", "statement_mismatch"), Dispute("kernel")));

        Assert.Multiple(() =>
        {
            Assert.That((settled.FullState, settled.FullOutcome), Is.EqualTo(("run", "statement_mismatch")), "the refusal stands in the stage");
            Assert.That(settled.ExecutionIntegrity, Is.EqualTo("disputed"), "the dispute is recorded in execution integrity");
            Assert.That(settled.Disputes, Is.EqualTo(1));
            Assert.That(settled.StatementIntegrity, Is.EqualTo("mismatch"));
        });
    }

    [Test]
    public void AFullCertificateHasItsFiveDimensionsTest()
    {
        var settled = ProofCertificateSettlement.Settle(Full(Accept("compare"), Accept("kernel")));

        Assert.That((settled.StatementIntegrity, settled.AxiomIntegrity, settled.KernelVerification, settled.KernelScope, settled.ExecutionIntegrity),
            Is.EqualTo(("matched", "standard", "two_kernels", "closure", "two_machines")));
    }

    #endregion

    #region Tools

    private static TestCaseData Cell(string name, ProofCertificateStateData state, string outcome, string execution, string assurance, string reasons, string alarms)
    {
        return new TestCaseData(state, outcome, execution, assurance, reasons, alarms).SetName($"{{m}}({name})");
    }

    private static ProofCertificateStateData Full(ProofStepData compare, ProofStepData kernel)
    {
        return new ProofCertificateStateData
        {
            Form = "export",
            Stages = "full",
            ProfilePinned = true,
            Binding = "bound",
            ChallengeExport = Accept("challenge_export"),
            Caps = new ProofStepData { Step = "caps", Execution = "completed", Outcome = "accepted" },
            Precheck = Accept("precheck"),
            Compare = compare,
            Kernel = kernel
        };
    }

    private static ProofCertificateStateData Checked(ProofStepData check, string stages, ProofStepData? fast = null, ProofStepData? compare = null, ProofStepData? kernel = null)
    {
        var state = Full(compare!, kernel!);
        state.Form = "compiled";
        state.Stages = stages;
        state.ExportCompiled = Accept("export_compiled");
        state.StatementCheck = check;
        state.Fast = fast;
        if (compare is null)
        {
            state.Caps = null;
            state.Precheck = null;
        }

        return state;
    }

    private static ProofCertificateStateData Both(ProofStepData fast, ProofStepData compare, ProofStepData kernel)
    {
        var state = Full(compare, kernel);
        state.Form = "compiled";
        state.Stages = "both";
        state.ExportCompiled = Accept("export_compiled");
        state.Fast = fast;
        return state;
    }

    private static ProofStepData Accept(string step)
    {
        return Reject(step, "accepted");
    }

    private static ProofStepData Reject(string step, string outcome)
    {
        return new ProofStepData
        {
            Step = step,
            Execution = "completed",
            Outcome = outcome,
            SettledBy = "copies",
            CopiesAsked = 2,
            CopiesCompleted = 2,
            MachinesAgreed = 2,
            Axioms = step == "compare" ? ["Classical.choice", "Quot.sound", "propext"] : []
        };
    }

    private static ProofStepData Fail(string step, string execution)
    {
        return new ProofStepData { Step = step, Execution = execution, Outcome = "undetermined", CopiesAsked = 2 };
    }

    private static ProofStepData Dispute(string step)
    {
        return new ProofStepData { Step = step, Execution = "completed", Outcome = "undetermined", Dispute = "no_majority", CopiesAsked = 2, CopiesCompleted = 2 };
    }

    #endregion
}
