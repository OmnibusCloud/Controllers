using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// An answer of a <c>replay</c> that no node makes: a text or a list that is not there, a word nobody knows, a number no
/// document can say. Each is refused as unreadable before anything of it is read, and the run goes on with the other
/// machines' answers; every honest answer passes.
/// </summary>
[TestFixture]
public sealed class ProofReplayAnswerRulesTests
{
    #region Sources

    private static readonly IReadOnlyDictionary<string, Action<object>> BROKEN = new Dictionary<string, Action<object>>(StringComparer.Ordinal)
    {
        ["profile: no ticket"] = made => ((ProofProfileMadeData)made).Ticket = null!,
        ["profile: no fault"] = made => ((ProofProfileMadeData)made).FaultCode = null!,
        ["profile: no digest"] = made => ((ProofProfileMadeData)made).Profile!.Sha256 = null!,
        ["profile: no steps"] = made => ((ProofProfileMadeData)made).Steps = null!,
        ["profile: an unknown fault"] = made => ((ProofProfileMadeData)made).FaultCode = "tired",
        ["profile: no number"] = made => ((ProofProfileMadeData)made).Seconds = double.NaN,
        ["challenge: no execution"] = made => ((ProofChallengeExportData)made).Execution = null!,
        ["challenge: no execution and no fault"] = made => ((ProofChallengeExportData)made).Execution = "",
        ["challenge: no refusal"] = made => ((ProofChallengeExportData)made).Refusal = null!,
        ["challenge: no message"] = made => ((ProofChallengeExportData)made).Message = null!,
        ["challenge: no digest"] = made => ((ProofChallengeExportData)made).Export!.Sha256 = null!,
        ["challenge: no verdict"] = made => ((ProofChallengeExportData)made).Precheck!.Verdict = null!,
        ["challenge: no reason"] = made => ((ProofChallengeExportData)made).Precheck!.Reason = null!,
        ["challenge: no axiom"] = made => ((ProofChallengeExportData)made).Precheck!.AxiomsUsed = [null!],
        ["export: no steps"] = made => ((ProofCompiledExportData)made).Steps = null!,
        ["export: no step"] = made => ((ProofCompiledExportData)made).Steps = [null!],
        ["export: an unknown execution of the check"] = made => ((ProofCompiledExportData)made).CheckExecution = "dreamt",
        ["export: an axiom without a name"] = made => ((ProofCompiledExportData)made).AxiomsUsed = [""],
        ["export: a long message"] = made => ((ProofCompiledExportData)made).Message = new string('m', ProofResultWords.MAX_MESSAGE_CHARACTERS + 1),
        ["modules: an unknown outcome"] = made => ((ProofReplayModulesData)made).Outcome = "maybe",
        ["modules: no digest"] = made => ((ProofReplayModulesData)made).RowsSha256 = null!,
        ["modules: fewer than none"] = made => ((ProofReplayModulesData)made).Accepted = -1,
        ["full: no verification"] = made => ((ProofVerificationResultData)made).Verification = null!,
        ["full: no outcome"] = made => ((ProofVerificationResultData)made).Outcome = null!,
        ["full: no message"] = made => ((ProofVerificationResultData)made).Ending!.Message = null!,
        ["full: half a character"] = made => ((ProofVerificationResultData)made).Ending!.Message = "half " + (char)0xD835,
        ["full: no theorems"] = made => ((ProofVerificationResultData)made).Theorems = null!,
        ["full: no end"] = made => ((ProofVerificationResultData)made).Seconds = double.PositiveInfinity,
        ["full: less than nothing"] = made => ((ProofVerificationResultData)made).PeakBytes = -1,
        ["full: no sandbox"] = made => ((ProofVerificationResultData)made).Sandbox = null!,
        ["full: no digest"] = made => ((ProofVerificationResultData)made).ExportSha256 = "0123"
    };

    private static IEnumerable<string> Names()
    {
        return BROKEN.Keys;
    }

    #endregion

    #region Tests

    [TestCaseSource(nameof(Names))]
    public async Task AnAnswerNoNodeMakesIsRefusedAndTheRunGoesOnTest(string name)
    {
        using var drive = new ProofReplayDrive();
        var kind = name[..name.IndexOf(':')];
        drive.Answer = (word, package, copy) =>
        {
            if (word != kind || copy != 0 || package is ProofVerificationPackageData { Verification: ProofResultWords.KERNEL } || package is ProofCompiledPackageData { Batch: [not 0, ..] })
                return null;

            var honest = drive.HonestAsync(package, copy).GetAwaiter().GetResult();
            Assert.That(ProofReplayAnswerRules.IsWellFormed(honest), Is.True, "an honest answer passes");
            BROKEN[name](honest);
            return new ProofReplayDrive.Said(honest);
        };
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, pinned: kind != "profile"), new ProofReplayOptionsData { Stages = ProofStages.Both });

        var certificate = await ProofReplayRunTests.Certified(drive);
        var ledger = await ProofReplayLedger.OpenAsync(drive.Taken, drive.Blobs);
        Assert.Multiple(() =>
        {
            Assert.That(ledger.Data.Rounds.SelectMany(round => round.Rejected).Select(count => (count.Name, count.Count)), Is.EqualTo(new[] { (ProofRunRefusals.UNREADABLE, 1) }));
            Assert.That(drive.Sent[kind + ProofReplayStep.AGAIN], Has.Count.EqualTo(1), "its package is asked of other machines");
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"));
        });
    }

    [Test]
    public void AFaultOfANodeIsOfTheFormTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var code in ProofResultWords.NODE_FAULTS)
            {
                Assert.That(ProofReplayAnswerRules.IsWellFormed(new ProofProfileMadeData { Ticket = "t", FaultCode = code, FaultMessage = "why" }), Is.True, code);
                Assert.That(ProofReplayAnswerRules.IsWellFormed(new ProofChallengeExportData { Ticket = "t", FaultCode = code, FaultMessage = "why" }), Is.True, code);
                Assert.That(ProofReplayAnswerRules.IsWellFormed(new ProofCompiledExportData { Ticket = "t", FaultCode = code, FaultMessage = "why" }), Is.True, code);
                Assert.That(ProofReplayAnswerRules.IsWellFormed(new ProofReplayModulesData { Ticket = "t", FaultCode = code, FaultMessage = "why" }), Is.True, code);
                Assert.That(ProofReplayAnswerRules.IsWellFormed(new ProofVerificationResultData { Verification = ProofResultWords.COMPARE, Ticket = "t", FaultCode = code, FaultMessage = "why" }), Is.True, code);
            }
        });
    }

    [Test]
    public void ARowOfAModuleIsHeldToItsFormTest()
    {
        ProofModuleRowData Row()
        {
            return new ProofModuleRowData { Index = 0, Module = "Sample", Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED, Seconds = 1 };
        }

        var broken = new Action<ProofModuleRowData>[] { row => row.Module = null!, row => row.Execution = "", row => row.Outcome = "maybe", row => row.Refusal = null!, row => row.Message = null!, row => row.Seconds = -1 };
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayAnswerRules.IsWellFormed(Row()), Is.True);
            Assert.That(ProofReplayAnswerRules.IsWellFormed((ProofModuleRowData?)null), Is.False);
            foreach (var (change, place) in broken.Select((change, place) => (change, place)))
            {
                var row = Row();
                change(row);
                Assert.That(ProofReplayAnswerRules.IsWellFormed(row), Is.False, $"change {place}");
            }
        });
    }

    #endregion
}
