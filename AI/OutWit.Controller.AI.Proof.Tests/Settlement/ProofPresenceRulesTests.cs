using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The presence rules: for each early ending the members it leaves out, and for the honest state
/// beside it the same members kept; and a settlement that gives a member a value its state forbids
/// is caught.
/// </summary>
[TestFixture]
public sealed class ProofPresenceRulesTests
{
    #region Sources

    private static IEnumerable<TestCaseData> Rules()
    {
        // Each rule twice: the state that leaves the member out, and the honest one that keeps it.
        yield return Rule("the profile did not settle", Made(Fail("profile", "timeout")), Pinned(), "versions.profile", "null");
        yield return Rule("the profile refused", Made(Refuse("profile", "profile_unavailable")), Made(Accept("profile")), "versions.profile", "null");
        yield return Rule("the challenge export did not settle", Stopped(state => state.ChallengeExport = Refuse("challenge_export", "challenge_error")), Pinned(), "claim.challenge.export_sha256", "null");
        yield return Rule("the challenge export's size goes with it", Stopped(state => state.ChallengeExport = Fail("challenge_export", "crashed")), Pinned(), "claim.challenge.export_bytes", "null");
        yield return Rule("the compiled export did not settle", Compiled(Refuse("export_compiled", "load_error")), Compiled(Accept("export_compiled")), "inputs.export", "null");
        yield return Rule("the fast stage did not run", Pinned(), Fast(Accept("fast")), "stages.fast", "not_run");
        yield return Rule("no fast copy completed", Fast(Fail("fast", "memory_cap")), Fast(Accept("fast")), "stages.fast.seconds", "null");
        yield return Rule("the caps passed the ceiling", OverTheCeiling(), Pinned(), "stages.full", "not_run");
        yield return Rule("no pre-check after the caps", OverTheCeiling(), Pinned(), "inputs.export.precheck", "null");
        yield return Rule("the pre-check did not settle", Changed(state => (state.Precheck, state.Compare, state.Kernel) = (null, Fail("compare", "timeout"), Fail("kernel", "timeout"))), Pinned(), "inputs.export.verified", "null");
        yield return Rule("a mismatch is never verified", Refused("export_digest_mismatch"), Refused("json_invalid"), "inputs.export.verified", "null");
        yield return Rule("no program after a refusal", Refused("term_too_deep"), Pinned(), "stages.full.verifications.ending", "null");
        yield return Rule("no measure after a refusal", Refused("export_size_mismatch"), Pinned(), "stages.full.verifications.peak_bytes", "null");
        yield return Rule("the pre-check's refusal is its verdict", Changed(state => (state.Precheck, state.Compare, state.Kernel) = (null, Dispute("compare"), Dispute("kernel"))), Refused("too_large"), "inputs.export.precheck", "null");
        yield return Rule("no closure without an accepted pre-check", Refused("index_invalid"), Pinned(), "stages.full.declarations", "null");
        yield return Rule("compare did not complete: no axioms", Changed(state => state.Compare = Fail("compare", "timeout")), Pinned(), "claim.theorems.axioms", "null");
        yield return Rule("compare did not complete: no union", Changed(state => state.Compare = Dispute("compare")), Pinned(), "dimensions.axiom_integrity.used", "null");
        yield return Rule("compare did not complete: no native count", Changed(state => state.Compare = Fail("compare", "unavailable")), Pinned(), "dimensions.axiom_integrity.native", "null");
        yield return Rule("compare did not complete: statements not checked", Changed(state => state.Compare = Fail("compare", "crashed")), Pinned(), "dimensions.statement_integrity", "not_checked");
        yield return Rule("compare did not complete: axioms not checked", Changed(state => state.Compare = Fail("compare", "cancelled")), Pinned(), "dimensions.axiom_integrity", "not_checked");
        yield return Rule("compare did not complete: no recipe", Changed(state => state.Compare = Fail("compare", "unsupported")), Pinned(), "recheck.recipe", "null");
        yield return Rule("compare did not complete: no commands", Changed(state => state.Compare = Fail("compare", "timeout")), Pinned(), "recheck.commands", "empty");
        yield return Rule("compare did not complete: no measured time", Changed(state => state.Compare = Fail("compare", "timeout")), Pinned(), "recheck.measured_seconds", "null");
        yield return Rule("no compare copy completed: no seconds", Changed(state => state.Compare = Fail("compare", "timeout")), Changed(state => state.Compare = Dispute("compare")), "stages.full.verifications.compare.seconds", "null");
        yield return Rule("no kernel copy completed: no seconds", Changed(state => state.Kernel = Fail("kernel", "timeout")), Pinned(), "stages.full.verifications.kernel.seconds", "null");
        yield return Rule("a fast-only certificate has no recipe", Fast(Accept("fast"), stages: "fast"), Fast(Accept("fast")), "recheck.recipe", "null");
        yield return Rule("a fast-only certificate has no full stage", Fast(Accept("fast"), stages: "fast"), Fast(Accept("fast")), "stages.full", "not_run");
        yield return Rule("neither kernel completed", Changed(state => (state.Compare, state.Kernel) = (Fail("compare", "timeout"), Fail("kernel", "timeout"))), Changed(state => state.Compare = Fail("compare", "timeout")), "dimensions.kernel_verification", "not_checked");
        yield return Rule("no verification settled", Made(Fail("profile", "unavailable")), Made(Refuse("profile", "profile_unavailable")), "dimensions.execution_integrity", "none");
    }

    #endregion

    #region Certificate Tests

    [TestCaseSource(nameof(Rules))]
    public void AnEarlyEndingLeavesTheMemberOutAndTheHonestStateKeepsItTest(ProofCertificateStateData ending, ProofCertificateStateData honest, string member, string demand)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofPresenceRules.Certificate(ending).Where(presence => presence.Member == member).Select(presence => presence.Demand), Is.EqualTo(new[] { demand }), "the ending leaves it out");
            Assert.That(ProofPresenceRules.Certificate(honest).Select(presence => presence.Member), Has.No.Member(member), "the honest state keeps it");
            Assert.That(ProofPresenceRules.Violations(ProofCertificateSettlement.Settle(ending), ProofPresenceRules.Certificate(ending)), Is.Empty);
        });
    }

    [Test]
    public void ASettlementThatBreaksAPresenceRuleIsCaughtTest()
    {
        var state = OverTheCeiling();
        var settled = ProofCertificateSettlement.Settle(state);
        var demands = ProofPresenceRules.Certificate(state);

        var ran = settled.Clone();
        ran.FullState = "run";
        var checkedStatements = settled.Clone();
        checkedStatements.StatementIntegrity = "matched";
        var outcome = settled.Clone();
        outcome.FullOutcome = "undetermined";

        Assert.Multiple(() =>
        {
            Assert.That(ProofPresenceRules.Violations(settled, demands), Is.Empty);
            Assert.That(ProofPresenceRules.Violations(ran, demands), Has.One.StartsWith("stages.full is 'run'"));
            Assert.That(ProofPresenceRules.Violations(checkedStatements, demands), Has.One.StartsWith("dimensions.statement_integrity is 'matched'"));
            Assert.That(ProofPresenceRules.Violations(outcome, demands), Has.One.StartsWith("stages.full.outcome is 'undetermined'"));
        });
    }

    [Test]
    public void EveryMemberIsDemandedOnceTest()
    {
        var demands = ProofPresenceRules.Certificate(Made(Fail("profile", "timeout")));

        Assert.That(demands.Select(presence => presence.Member), Is.Unique);
    }

    #endregion

    #region Row Tests

    [Test]
    public void ARowNoNodeAnsweredHasNoVerdictPathOrMeasureTest()
    {
        var refused = ProofRowSettlement.Settle(new ProofRowStateData { Status = "refused", Code = "command_not_allowed", Expected = "none", Binding = "bound" });
        var demands = ProofPresenceRules.Row(refused).ToDictionary(presence => presence.Member, presence => presence.Demand);

        Assert.Multiple(() =>
        {
            Assert.That(demands, Does.ContainKey("path").WithValue("none"));
            Assert.That(demands, Does.ContainKey("heartbeats").WithValue("null"));
            Assert.That(demands, Does.ContainKey("verdict").WithValue("none"));
            Assert.That(demands, Does.ContainKey("recheck").WithValue("null"));
            Assert.That(ProofPresenceRules.Violations(refused), Is.Empty);
        });
    }

    [Test]
    public void AnAnsweredRowKeepsItsPathAndHeartbeatsTest()
    {
        var row = ProofRowSettlement.Settle(new ProofRowStateData
        {
            Status = "ok",
            First = new ProofRowAnswerData { Verdict = "rejected", Execution = "completed", Path = "pool", Copies = 1, Machines = 1 },
            Expected = "none",
            Binding = "bound"
        });

        Assert.Multiple(() =>
        {
            Assert.That(ProofPresenceRules.Row(row).Select(presence => presence.Member), Has.No.Member("path").And.No.Member("heartbeats"));
            Assert.That(ProofPresenceRules.Row(row).Select(presence => presence.Member), Has.Member("export_sha256"), "a row that is not accepted has no export digest");
        });
    }

    [Test]
    public void ARowSettlementThatBreaksAPresenceRuleIsCaughtTest()
    {
        var timedOut = ProofRowSettlement.Settle(new ProofRowStateData
        {
            Status = "ok",
            First = new ProofRowAnswerData { Verdict = "undetermined", Execution = "timeout", Path = "fresh", Copies = 1, Machines = 1 },
            Expected = "none",
            Binding = "bound"
        });

        var kept = timedOut.Clone();
        kept.HeartbeatsKept = true;
        var counted = timedOut.Clone();
        counted.Counted = "unverified";

        Assert.Multiple(() =>
        {
            Assert.That(ProofPresenceRules.Violations(timedOut), Is.Empty);
            Assert.That(ProofPresenceRules.Violations(kept), Has.One.StartsWith("heartbeats is 'kept'"), "a count nobody took");
            Assert.That(ProofPresenceRules.Violations(counted), Has.One.StartsWith("counted is 'unverified'"));
        });
    }

    #endregion

    #region Tools

    private static TestCaseData Rule(string name, ProofCertificateStateData ending, ProofCertificateStateData honest, string member, string demand)
    {
        return new TestCaseData(ending, honest, member, demand).SetName($"{{m}}({name})");
    }

    private static ProofCertificateStateData Pinned()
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
            Compare = Accept("compare"),
            Kernel = Accept("kernel")
        };
    }

    private static ProofCertificateStateData Changed(Action<ProofCertificateStateData> change)
    {
        var state = Pinned();
        change(state);
        return state;
    }

    private static ProofCertificateStateData Stopped(Action<ProofCertificateStateData> change)
    {
        return Changed(state =>
        {
            (state.Caps, state.Precheck, state.Compare, state.Kernel) = (null, null, null, null);
            change(state);
        });
    }

    private static ProofCertificateStateData OverTheCeiling()
    {
        return Changed(state => (state.Caps, state.Precheck, state.Compare, state.Kernel) = (Refuse("caps", "cap_over_ceiling"), null, null, null));
    }

    private static ProofCertificateStateData Made(ProofStepData profile)
    {
        var state = Pinned();
        state.ProfilePinned = false;
        state.Profile = profile;
        if (profile.Outcome == "accepted")
            return state;

        state.ChallengeExport = null;
        state.Caps = null;
        state.Precheck = null;
        state.Compare = null;
        state.Kernel = null;
        return state;
    }

    private static ProofCertificateStateData Compiled(ProofStepData export)
    {
        var state = Pinned();
        state.Form = "compiled";
        state.ExportCompiled = export;
        if (export.Outcome == "accepted")
            return state;

        state.Caps = null;
        state.Precheck = null;
        state.Compare = null;
        state.Kernel = null;
        return state;
    }

    private static ProofCertificateStateData Fast(ProofStepData fast, string stages = "both")
    {
        var state = Compiled(Accept("export_compiled"));
        state.Stages = stages;
        state.Fast = fast;
        return state;
    }

    private static ProofCertificateStateData Refused(string code)
    {
        return Changed(state => (state.Precheck, state.Compare, state.Kernel) = (Refuse("precheck", code), Refuse("compare", code), Refuse("kernel", code)));
    }

    private static ProofStepData Accept(string step)
    {
        return new ProofStepData { Step = step, Execution = "completed", Outcome = "accepted", SettledBy = "copies", CopiesAsked = 2, CopiesCompleted = 2, MachinesAgreed = 2 };
    }

    private static ProofStepData Refuse(string step, string code)
    {
        var refused = Accept(step);
        refused.Outcome = "undetermined";
        refused.Refusal = code;
        if (step == "caps")
            refused.SettledBy = "";

        return refused;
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
