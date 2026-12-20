using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// What two copies of one package of a <c>replay</c> must answer alike, member by member of every verification's answer:
/// a change of what a certificate rests on makes another answer and gives the dispute its cause; a change of what a
/// machine alone decides (its time, its memory, its sandbox) does not.
/// </summary>
[TestFixture]
public sealed class ProofReplayKeysTests
{
    #region Constants

    private const string OTHER = "1111111111111111111111111111111111111111111111111111111111111111";

    private const string EXPORT = "2222222222222222222222222222222222222222222222222222222222222222";

    private const string CHALLENGE = "3333333333333333333333333333333333333333333333333333333333333333";

    private static readonly IReadOnlyDictionary<string, Action<ProofReplayCopyData>> CHANGES = new Dictionary<string, Action<ProofReplayCopyData>>(StringComparer.Ordinal)
    {
        ["profile: the manifest"] = copy => copy.Profile!.Profile!.ManifestSha256 = OTHER,
        ["profile: the document"] = copy => copy.Profile!.Profile!.Sha256 = OTHER,
        ["profile: the id"] = copy => copy.Profile!.Profile!.Id = "another",
        ["profile: the files"] = copy => copy.Profile!.EnvironmentFiles++,
        ["profile: the bytes"] = copy => copy.Profile!.EnvironmentBytes++,
        ["profile: the packed files"] = copy => copy.Profile!.LtarFiles++,
        ["profile: the seconds"] = copy => copy.Profile!.Seconds++,
        ["profile: the blob"] = copy => copy.Profile!.Profile!.BlobId = Guid.NewGuid(),
        ["challenge: the export"] = copy => copy.Challenge!.Export!.Sha256 = OTHER,
        ["challenge: its size"] = copy => copy.Challenge!.Export!.Bytes++,
        ["challenge: the counts"] = copy => copy.Challenge!.Precheck!.Constants++,
        ["challenge: the refusal"] = copy => copy.Challenge!.Refusal = ProofResultWords.CHALLENGE_ERROR,
        ["challenge: the packed export"] = copy => copy.Challenge!.Export!.BlobSha256 = OTHER,
        ["challenge: the memory"] = copy => copy.Challenge!.PeakBytes = 5,
        ["export: the export"] = copy => copy.Export!.Export!.Sha256 = OTHER,
        ["export: the challenge"] = copy => copy.Export!.ChallengeSha256 = OTHER,
        ["export: the counts"] = copy => copy.Export!.Precheck!.Lines++,
        ["export: the refusal"] = copy => copy.Export!.Refusal = ProofExportCodes.JSON_INVALID,
        ["export: the check's axioms"] = copy => copy.Export!.AxiomsUsed = ["propext"],
        ["export: the seconds"] = copy => copy.Export!.Seconds = 900,
        ["check: the outcome"] = copy => copy.Export!.CheckOutcome = ProofResultWords.STATEMENT_MISMATCH,
        ["check: the message"] = copy => copy.Export!.CheckMessage = "the statement differs",
        ["check: the axioms"] = copy => copy.Export!.AxiomsUsed = ["propext"],
        ["check: the axioms' order"] = copy => copy.Export!.AxiomsUsed!.Reverse(),
        ["check: the export"] = copy => copy.Export!.Export!.Sha256 = OTHER,
        ["fast: the outcome"] = copy => copy.Modules!.Outcome = ProofResultWords.KERNEL_REJECTED,
        ["fast: the refusal"] = copy => copy.Modules!.Refusal = "load_error",
        ["fast: the modules"] = copy => copy.Modules!.Modules++,
        ["fast: a module's outcome"] = copy => copy.Rows[1].Outcome = ProofResultWords.KERNEL_REJECTED,
        ["fast: a module's refusal"] = copy => copy.Rows[1].Refusal = "load_error",
        ["fast: a module's seconds"] = copy => copy.Rows[1].Seconds = 900,
        ["fast: the rows' blob"] = copy => copy.Modules!.RowsBlobId = Guid.NewGuid(),
        ["full: the outcome"] = copy => copy.Verification!.Outcome = ProofResultWords.KERNEL_REJECTED,
        ["full: the refusal"] = copy => copy.Verification!.Refusal = ProofRunRefusals.EXPORT_DIGEST_MISMATCH,
        ["full: the export"] = copy => copy.Verification!.ExportSha256 = OTHER,
        ["full: the challenge's export"] = copy => copy.Verification!.ChallengeExportSha256 = OTHER,
        ["full: the verdict"] = copy => copy.Verification!.Precheck!.Verdict = ProofExportCodes.JSON_INVALID,
        ["full: the counts"] = copy => copy.Verification!.Precheck!.Theorems++,
        ["full: the axioms"] = copy => copy.Verification!.Precheck!.AxiomsUsed!.Add("a.new.axiom"),
        ["full: the axioms' order"] = copy => copy.Verification!.Precheck!.AxiomsUsed!.Reverse(),
        ["full: the memory"] = copy => copy.Verification!.PeakBytes = 5,
        ["full: the sandbox"] = copy => copy.Verification!.Sandbox = ProofResultWords.NONE,
        ["full: the caps"] = copy => copy.Verification!.Caps = new ProofCapsData { MemoryBytes = 1, WallSeconds = 2 }
    };

    #endregion

    #region Key Tests

    [TestCase("profile: the manifest", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("profile: the document", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("profile: the id", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("profile: the files", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("profile: the bytes", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("profile: the packed files", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("profile: the seconds", null)]
    [TestCase("profile: the blob", null)]
    [TestCase("challenge: the export", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("challenge: its size", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("challenge: the counts", ProofRunWords.PRECHECK_DIFFERS)]
    [TestCase("challenge: the refusal", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("challenge: the packed export", null)]
    [TestCase("challenge: the memory", null)]
    [TestCase("export: the export", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("export: the challenge", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("export: the counts", ProofRunWords.PRECHECK_DIFFERS)]
    [TestCase("export: the refusal", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("export: the check's axioms", null, TestName = "{m}(the statement check is a step of its own)")]
    [TestCase("export: the seconds", null)]
    [TestCase("check: the outcome", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("check: the message", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("check: the axioms", ProofRunWords.AUDIT_DIFFERS)]
    [TestCase("check: the axioms' order", null)]
    [TestCase("check: the export", null, TestName = "{m}(a copy whose export differs lied there once, not twice)")]
    [TestCase("fast: the outcome", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("fast: the refusal", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("fast: the modules", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("fast: a module's outcome", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("fast: a module's refusal", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("fast: a module's seconds", null)]
    [TestCase("fast: the rows' blob", null)]
    [TestCase("full: the outcome", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("full: the refusal", ProofRunWords.OUTCOMES_DIFFER)]
    [TestCase("full: the export", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("full: the challenge's export", ProofRunWords.DIGESTS_DIFFER)]
    [TestCase("full: the verdict", ProofRunWords.PRECHECK_DIFFERS)]
    [TestCase("full: the counts", ProofRunWords.PRECHECK_DIFFERS)]
    [TestCase("full: the axioms", ProofRunWords.AUDIT_DIFFERS)]
    [TestCase("full: the axioms' order", null)]
    [TestCase("full: the memory", null)]
    [TestCase("full: the sandbox", null)]
    [TestCase("full: the caps", null)]
    public void ACopyThatDiffersInOneMemberTest(string change, string? cause)
    {
        var verification = change[..change.IndexOf(':')];
        var other = Copy(verification);
        CHANGES[change](other);

        var (first, second) = (Key(Copy(verification), verification), Key(other, verification));
        Assert.That(ProofReplayKey.Cause(first, second), Is.EqualTo(cause), $"{first} against {second}");
    }

    [Test]
    public void EveryChangeHasItsCaseTest()
    {
        var cases = typeof(ProofReplayKeysTests).GetMethod(nameof(ACopyThatDiffersInOneMemberTest))!.GetCustomAttributes(typeof(TestCaseAttribute), false).Cast<TestCaseAttribute>().Select(test => (string)test.Arguments[0]!);
        Assert.That(cases, Is.EquivalentTo(CHANGES.Keys));
    }

    #endregion

    #region Tools

    private static ProofReplayKey Key(ProofReplayCopyData copy, string verification)
    {
        var view = ProofReplayKeys.View(copy, verification switch
        {
            "profile" => ProofResultWords.PROFILE,
            "challenge" => ProofResultWords.CHALLENGE_EXPORT,
            "export" => ProofResultWords.EXPORT_COMPILED,
            "check" => ProofRunWords.STATEMENT_CHECK,
            "fast" => ProofResultWords.FAST,
            _ => ProofResultWords.COMPARE
        });
        Assert.That(view.IsAnswer, Is.True, "the copy is an answer");
        return view.Key!.Value;
    }

    /// <summary>An honest copy of a verification.</summary>
    private static ProofReplayCopyData Copy(string verification)
    {
        var copy = new ProofReplayCopyData { Ticket = "ticket", Bound = true };
        switch (verification)
        {
            case "profile":
                copy.Profile = new ProofProfileMadeData
                {
                    Ticket = "ticket", Profile = new ProofProfileRefData { Id = "a-revision", ManifestSha256 = EXPORT, Sha256 = CHALLENGE, Bytes = 10 }, LtarFiles = 3, LtarBytes = 300, EnvironmentFiles = 30,
                    EnvironmentBytes = 3_000, Seconds = 1
                };
                break;
            case "challenge":
                copy.Challenge = new ProofChallengeExportData { Ticket = "ticket", Execution = ProofResultWords.COMPLETED, Export = Export(CHALLENGE), Precheck = Precheck(CHALLENGE), PeakBytes = 1 << 20 };
                break;
            case "export" or "check":
                copy.Export = new ProofCompiledExportData
                {
                    Ticket = "ticket", Execution = ProofResultWords.COMPLETED, Export = Export(EXPORT), Precheck = Precheck(EXPORT), ChallengeSha256 = CHALLENGE, CheckOutcome = ProofRunWords.PASSED,
                    CheckExecution = ProofResultWords.COMPLETED, AxiomsUsed = [.. ProofAxioms.STANDARD], Seconds = 5
                };
                break;
            case "fast":
                copy.Modules = new ProofReplayModulesData { Ticket = "ticket", Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED, Modules = 2, Accepted = 2 };
                copy.Rows = [.. new[] { 4, 5 }.Select(index => new ProofModuleRowData { Index = index, Module = $"Sample.M{index}", Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED, Seconds = 1 })];
                break;
            default:
                copy.Verification = new ProofVerificationResultData
                {
                    Ticket = "ticket", Verification = ProofResultWords.COMPARE, Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED, ExportSha256 = EXPORT, ChallengeExportSha256 = CHALLENGE,
                    Precheck = Precheck(EXPORT), PeakBytes = 1 << 20, Sandbox = ProofResultWords.BWRAP
                };
                break;
        }

        return copy;
    }

    private static ProofExportBlobData Export(string sha256)
    {
        return new ProofExportBlobData { BlobId = Guid.NewGuid(), BlobSha256 = CHALLENGE, BlobBytes = 20, Sha256 = sha256, Bytes = 1_000 };
    }

    private static ProofExportCheckData Precheck(string sha256)
    {
        return new ProofExportCheckData
        {
            Verdict = ProofExportCodes.ACCEPTED, Sha256 = sha256, Bytes = 1_000, Lines = 50, Names = 10, Levels = 2, Expressions = 30, Constants = 8, Theorems = 1, LongestLine = 80, LargestLiteralDigits = 1,
            DeepestTerm = 6, DuplicatesChecked = true, AxiomsUsed = [.. ProofAxioms.STANDARD]
        };
    }

    #endregion
}
