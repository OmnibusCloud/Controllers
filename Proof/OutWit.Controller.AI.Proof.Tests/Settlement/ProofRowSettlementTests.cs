using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The settlement of a <c>check</c> row over every combination the documents' contract allows
/// (<see cref="ProofRowCombinations"/>), each held to its expected settlement written as data
/// (<see cref="ProofRowExpectations"/>) and to the presence rules; and the cases the contract names
/// one by one, the re-check's acceptance that goes to the dispute round among them.
/// </summary>
[TestFixture]
public sealed class ProofRowSettlementTests
{
    #region Constants

    private const int MAX_PRINTED = 20;

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Families()
    {
        // The combinations of each family, counted: a change of the generation shows here.
        var counts = new Dictionary<string, int>
        {
            ["refused"] = 108,
            ["no_result"] = 138,
            ["accepted"] = 528,
            ["undetermined"] = 48,
            ["split"] = 192
        };

        foreach (var family in ProofRowCombinations.Families())
            yield return new TestCaseData(family, counts.GetValueOrDefault(family, 1206)).SetName($"{{m}}({family})");
    }

    #endregion

    #region Combination Tests

    [TestCaseSource(nameof(Families))]
    public void EveryRowSettlesAsTheContractSaysTest(string family, int count)
    {
        var rows = 0;
        var differences = new List<string>();

        foreach (var state in ProofRowCombinations.Family(family))
        {
            rows++;
            var actual = ProofRowSettlement.Settle(state);
            var (expected, rule) = ProofRowExpectations.Of(state);

            var found = ProofSettlementAssert.Differences(actual, expected).Concat(ProofPresenceRules.Violations(actual)).ToList();
            if (found.Count > 0 && differences.Count < MAX_PRINTED)
                differences.Add($"{ProofSettlementAssert.Describe(state)} [{rule}]: {string.Join("; ", found)}");
        }

        Assert.Multiple(() =>
        {
            Assert.That(differences, Is.Empty, "rows that settle otherwise than the contract says (the first ones)");
            Assert.That(rows, Is.EqualTo(count), "the combinations of the family");
        });
    }

    #endregion

    #region Named Tests

    [Test]
    public void AnAcceptanceTheRecheckFindsGoesToTheDisputeRoundAndCountsOnlyConfirmedTest()
    {
        var confirmed = Recheck("rejected", "accepted", Resolved("accepted"), Confirmation("confirmed"));
        var refused = Recheck("rejected", "accepted", Resolved("accepted"), Confirmation("refused", "statement_mismatch"));
        var kept = Recheck("rejected", "accepted", Resolved("rejected"), null);
        var standing = Recheck("rejected", "accepted", new ProofRowAnswerData { Dispute = "no_majority" }, null);

        Assert.Multiple(() =>
        {
            Assert.That(Words(confirmed), Is.EqualTo(("accepted", "dispute", "disagree", "verified", "complete")), "confirmed in the dispute round's package");
            Assert.That(Words(refused), Is.EqualTo(("accepted", "dispute", "disagree", "unverified", "partial")), "a refused confirmation is never a verified acceptance");
            Assert.That(refused.Alarms, Is.EqualTo(new[] { "accepted_confirmation_refused" }));
            Assert.That(Words(kept), Is.EqualTo(("rejected", "dispute", "disagree", "none", "complete")), "the round gave the first verdict: the re-check disagreed");
            Assert.That((standing.Status, standing.Code, standing.Verdict, standing.Assurance), Is.EqualTo(("disputed", "no_majority", "none", "disputed")));
        });
    }

    [Test]
    public void TwoEqualAnswersOfTheRepairRoundSettleARowAsTwoMachinesDoTest()
    {
        static ProofRowSettlementData Repaired(int machines, string binding)
        {
            return ProofRowSettlement.Settle(new ProofRowStateData
            {
                Status = "ok",
                First = new ProofRowAnswerData { Verdict = "rejected", Execution = "completed", Path = "pool", Copies = 2, Machines = machines },
                Expected = "none",
                Binding = binding
            });
        }

        var two = Repaired(2, "bound");
        var unbound = Repaired(0, "unbound");

        Assert.Multiple(() =>
        {
            Assert.That((two.Copies, two.SettledBy, two.Assurance, two.RecheckResult), Is.EqualTo((2, "copies", "complete", (string?)null)));
            Assert.That((unbound.Copies, unbound.SettledBy, unbound.Assurance), Is.EqualTo((2, "one_copy", "partial")), "the two may be one machine's");
        });
    }

    [Test]
    public void AnswersAreComparedByTheirAxiomsAndTheirExportsTooTest()
    {
        static ProofRowSettlementData Settle(ProofRowAnswerData first, ProofRowAnswerData? recheck, ProofRowAnswerData? dispute)
        {
            return ProofRowSettlement.Settle(new ProofRowStateData { Status = "ok", First = first, Recheck = recheck, Dispute = dispute, Expected = "none", Binding = "bound" });
        }

        static ProofRowAnswerData Answer(string verdict, int machines, string[]? axioms = null, string export = "", string outcome = "")
        {
            return new ProofRowAnswerData { Verdict = verdict, Execution = "completed", Path = "fresh", Copies = machines, Machines = machines, Axioms = [.. axioms ?? []], ExportSha256 = export, Dispute = outcome };
        }

        var otherAxioms = Settle(Answer("incomplete", 1, ["sorryAx"]), Answer("incomplete", 2, ["propext", "sorryAx"]), null);
        var otherExport = Settle(Answer("accepted", 1, export: "a"), null, Answer("accepted", 1, export: "b", outcome: "too_few_copies"));
        var noExport = Settle(Answer("accepted", 1), null, Answer("accepted", 1, export: "b", outcome: "too_few_copies"));
        var neither = Settle(Answer("accepted", 1), null, Answer("accepted", 1, outcome: "too_few_copies"));

        Assert.Multiple(() =>
        {
            Assert.That((otherAxioms.RecheckResult, otherAxioms.RecheckVerdict, otherAxioms.Answer, otherAxioms.Copies), Is.EqualTo(("disagree", "incomplete", "recheck", 2)),
                "one verdict with other axioms is another answer");
            Assert.That((otherExport.Status, otherExport.Code, otherExport.RecheckResult), Is.EqualTo(("disputed", "too_few_copies", (string?)null)), "two exports of one item cannot both be right");
            Assert.That((noExport.Status, noExport.Answer, noExport.SettledBy, noExport.Copies), Is.EqualTo(("ok", "dispute", "one_copy", 2)), "the row has the export one of them made");
            Assert.That((neither.Status, neither.Answer, neither.SettledBy), Is.EqualTo(("ok", "first", "one_copy")));
        });
    }

    [Test]
    public void ARowIsDisputedOnlyWhenAnAnswerContradictsAnotherTest()
    {
        var nothing = new ProofRowAnswerData { Dispute = "too_few_copies" };
        var same = new ProofRowAnswerData { Verdict = "rejected", Execution = "completed", Path = "fresh", Copies = 1, Machines = 1, Dispute = "too_few_copies" };
        var other = new ProofRowAnswerData { Verdict = "incomplete", Execution = "completed", Path = "fresh", Copies = 1, Machines = 1, Dispute = "too_few_copies" };
        var silent = new ProofRowAnswerData();

        static ProofRowSettlementData Settle(ProofRowAnswerData? recheck, ProofRowAnswerData dispute)
        {
            return ProofRowSettlement.Settle(new ProofRowStateData
            {
                Status = "ok",
                First = new ProofRowAnswerData { Verdict = "rejected", Execution = "completed", Path = "pool", Copies = 1, Machines = 1 },
                Recheck = recheck,
                Dispute = dispute,
                Expected = "none",
                Binding = "bound"
            });
        }

        Assert.Multiple(() =>
        {
            Assert.That(Words(Settle(null, nothing)), Is.EqualTo(("rejected", "one_copy", (string?)null, "none", "partial")), "a lone answer of the repair round, and no third opinion came");
            Assert.That(Words(Settle(silent, nothing)), Is.EqualTo(("rejected", "one_copy", (string?)null, "none", "partial")), "a re-check nobody answered is none");
            Assert.That(Words(Settle(silent, same)), Is.EqualTo(("rejected", "one_copy", (string?)"agree", "none", "partial")));
            Assert.That((Settle(silent, other).Status, Settle(silent, other).RecheckResult), Is.EqualTo(("disputed", "disputed")));
            Assert.That((Settle(null, other).Status, Settle(null, other).RecheckResult), Is.EqualTo(("disputed", (string?)null)), "it was never re-checked");
        });
    }

    [Test]
    public void ARefusedRowIsCompleteAndNoRowWithoutAResultIsTest()
    {
        var refused = ProofRowSettlement.Settle(new ProofRowStateData { Status = "refused", Code = "command_not_allowed", Expected = "accepted", Binding = "bound" });
        var silent = ProofRowSettlement.Settle(new ProofRowStateData { Status = "no_result", Code = "no_answer", Expected = "accepted", Binding = "bound" });

        Assert.Multiple(() =>
        {
            Assert.That((refused.Status, refused.Code, refused.Assurance, refused.Path, refused.ExpectedAgreement), Is.EqualTo(("refused", "command_not_allowed", "complete", "none", "n/a")),
                "complete means the refusal policy ran in full");
            Assert.That((silent.Status, silent.Assurance, silent.SettledBy, silent.Counted), Is.EqualTo(("no_result", "partial", "", "none")));
        });
    }

    [Test]
    public void AnAcceptedRowCountsVerifiedOnlyWhenConfirmedTest()
    {
        var notAsked = First("accepted", Confirmation("not_asked"));
        var unavailable = First("accepted", Confirmation("unavailable"));
        var confirmed = First("accepted", Confirmation("confirmed"));

        Assert.Multiple(() =>
        {
            Assert.That((notAsked.Counted, notAsked.Assurance, notAsked.ConfirmationScope), Is.EqualTo(("unverified", "partial", "artifact")));
            Assert.That((unavailable.Counted, unavailable.Assurance), Is.EqualTo(("unverified", "partial")));
            Assert.That((confirmed.Counted, confirmed.Assurance, confirmed.Verdict), Is.EqualTo(("verified", "complete", "accepted")), "the verdict stays the elaborator's");
        });
    }

    [Test]
    public void AFlipIsReportedAndNoLieTest()
    {
        var flip = Recheck("budget", "rejected", null, null, flip: true);

        Assert.Multiple(() =>
        {
            Assert.That((flip.Verdict, flip.Flip, flip.RecheckResult, flip.SettledBy), Is.EqualTo(("rejected", true, "disagree", "copies")), "the re-check's two copies settle the row");
            Assert.That(flip.ExpectedAgreement, Is.EqualTo("n/a"), "no label was given");
        });
    }

    [Test]
    public void ALabelIsHeldOnlyToASettledMathematicalVerdictTest()
    {
        static string Agreement(string verdict, string expected)
        {
            return ProofRowSettlement.Settle(new ProofRowStateData
            {
                Status = "ok",
                First = new ProofRowAnswerData { Verdict = verdict, Execution = verdict == "undetermined" ? "timeout" : "completed", Path = "pool", Copies = 1 },
                Expected = expected,
                Binding = "bound"
            }).ExpectedAgreement;
        }

        Assert.Multiple(() =>
        {
            Assert.That(Agreement("rejected", "not_accepted"), Is.EqualTo("agree"));
            Assert.That(Agreement("incomplete", "accepted"), Is.EqualTo("disagree"));
            Assert.That(Agreement("budget", "accepted"), Is.EqualTo("n/a"), "the budget is no evidence");
            Assert.That(Agreement("challenge_error", "not_accepted"), Is.EqualTo("n/a"));
            Assert.That(Agreement("undetermined", "not_accepted"), Is.EqualTo("n/a"), "a missing answer is never a disagreement");
        });
    }

    #endregion

    #region Tools

    private static (string, string, string?, string, string) Words(ProofRowSettlementData row)
    {
        return (row.Verdict, row.SettledBy, row.RecheckResult, row.Counted, row.Assurance);
    }

    private static ProofRowSettlementData First(string verdict, ProofRowConfirmationData? confirmation)
    {
        return ProofRowSettlement.Settle(new ProofRowStateData
        {
            Status = "ok",
            First = new ProofRowAnswerData { Verdict = verdict, Execution = "completed", Path = "pool", Copies = 1, Machines = 1 },
            Confirmation = confirmation,
            Expected = "none",
            Binding = "bound"
        });
    }

    private static ProofRowSettlementData Recheck(string first, string recheck, ProofRowAnswerData? dispute, ProofRowConfirmationData? confirmation, bool flip = false)
    {
        return ProofRowSettlement.Settle(new ProofRowStateData
        {
            Status = "ok",
            Flip = flip,
            First = new ProofRowAnswerData { Verdict = first, Execution = "completed", Path = "pool", Copies = 1, Machines = 1 },
            Recheck = new ProofRowAnswerData { Verdict = recheck, Execution = "completed", Path = "fresh", Copies = 2, Machines = 2 },
            Dispute = dispute,
            Confirmation = confirmation,
            Expected = "none",
            Binding = "bound"
        });
    }

    private static ProofRowAnswerData Resolved(string verdict)
    {
        return new ProofRowAnswerData { Verdict = verdict, Execution = "completed", Path = "fresh", Copies = 2, Machines = 2, Dispute = "resolved" };
    }

    private static ProofRowConfirmationData Confirmation(string result, string code = "")
    {
        return new ProofRowConfirmationData { Result = result, Code = code, SettledBy = result is "confirmed" or "refused" ? "copies" : "", Copies = 2, Machines = 2 };
    }

    #endregion
}
