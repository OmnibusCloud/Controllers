using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// A copy that lies, in each verification of a <c>replay</c>: its answer differs from the other copy's, so the package
/// goes out once more to three machines, whose answer settles it (never the first that came in); the lying copy is
/// counted among the lies, and the certificate is the honest one. Where the three do not settle it, the dispute stands
/// and the run claims nothing of that step.
/// </summary>
[TestFixture]
public sealed class ProofReplayDisputeTests
{
    #region Constants

    private const string OTHER = "1111111111111111111111111111111111111111111111111111111111111111";

    #endregion

    #region Lie Tests

    [TestCase("profile", "", ProofRunWords.COMPILED, "lies profile_disagree")]
    [TestCase("challenge", "", ProofRunWords.EXPORT, "lies challenge_export_disagree")]
    [TestCase("export", "", ProofRunWords.COMPILED, "lies")]
    [TestCase("export", ProofRunWords.STATEMENT_CHECK, ProofRunWords.COMPILED, "lies statement_checks_disagree")]
    [TestCase("modules", "", ProofRunWords.COMPILED, "lies")]
    [TestCase("full", ProofResultWords.COMPARE, ProofRunWords.EXPORT, "lies")]
    [TestCase("full", ProofResultWords.KERNEL, ProofRunWords.EXPORT, "lies")]
    public async Task ALyingCopyIsOutvotedAndCountedTest(string round, string verification, string form, string alarms)
    {
        using var drive = new ProofReplayDrive();
        // The liar answers first: a settlement that took the first answer would take the lie.
        drive.Answer = (word, package, copy) => word == round && copy == 0 && Of(package, verification) ? new ProofReplayDrive.Said(Lie(drive, package, verification)) : null;
        await drive.RunAsync(await drive.SubmitAsync(form, pinned: round != "profile"), new ProofReplayOptionsData { Stages = form == ProofRunWords.COMPILED ? ProofStages.Both : ProofStages.Full });

        var certificate = await ProofReplayRunTests.Certified(drive);
        var integrity = await drive.DocumentAsync("integrity");
        var summary = integrity.GetProperty("summary");
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"), "the honest answer stands");
            Assert.That(drive.Sent[round + " again"], Has.Count.EqualTo(1), "the package whose copies differ goes out once more");
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.EqualTo(1), "the lying copy is counted");
            Assert.That(summary.GetProperty("disputes_resolved").GetInt32(), Is.EqualTo(1), "the dispute settled it");
            Assert.That(summary.GetProperty("dispute_outcomes").GetProperty(ProofRunWords.RESOLVED).GetInt32(), Is.EqualTo(1));
            Assert.That(string.Join(' ', Alarms(integrity)), Is.EqualTo(alarms), "what a person must look at");

            // The certificate repeats what the integrity document counts: the lies and the binding of every copy; the
            // disputes of the steps it rests on, which a statement check the full stage stood over is none of.
            var execution = certificate.GetProperty("dimensions").GetProperty("execution_integrity");
            Assert.That(execution.GetProperty("lies").GetInt32(), Is.EqualTo(summary.GetProperty("lies").GetInt32()), "the certificate's lies are the integrity document's");
            Assert.That(execution.GetProperty("binding").GetString(), Is.EqualTo(summary.GetProperty("binding").GetString()));
            Assert.That(execution.GetProperty("disputes").GetInt32(), Is.EqualTo(verification == ProofRunWords.STATEMENT_CHECK ? 0 : summary.GetProperty("disputes").GetInt32()));
        });
    }

    [Test]
    public async Task AnswersThatDifferAgainLeaveTheDisputeStandingTest()
    {
        using var drive = new ProofReplayDrive();
        // Compare's copies differ in both rounds: one accepts, the others each say another thing.
        drive.Answer = (word, package, copy) => package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } full && word.StartsWith("full", StringComparison.Ordinal)
            ? new ProofReplayDrive.Said(copy == 0 ? ProofReplayDrive.Verified(full, ProofResultWords.ACCEPTED)
                : copy == 1 ? ProofReplayDrive.Verified(full, ProofResultWords.KERNEL_REJECTED) : ProofReplayDrive.Verified(full, ProofResultWords.STATEMENT_MISMATCH))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var integrity = await drive.DocumentAsync("integrity");
        var summary = integrity.GetProperty("summary");
        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "a dispute that stands claims nothing");
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.Not.EqualTo(ProofResultWords.ACCEPTED));
            Assert.That(summary.GetProperty("disputed").GetInt32(), Is.EqualTo(1));
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.Zero, "no lie is counted where nothing settled");
            Assert.That(Alarms(integrity), Does.Contain(ProofRunWords.DISPUTED));
        });
    }

    #endregion

    #region Tools

    /// <summary>Whether the package is the verification the test lies in (any, when it names none).</summary>
    private static bool Of(object package, string verification)
    {
        return verification switch
        {
            "" or ProofRunWords.STATEMENT_CHECK => package is not ProofCompiledPackageData { Verification: ProofResultWords.FAST } batch || batch.Batch[0] == 0,
            _ => package is ProofVerificationPackageData full && full.Verification == verification
        };
    }

    /// <summary>The honest answer with one thing changed that the verification's key reads.</summary>
    private static object Lie(ProofReplayDrive drive, object package, string verification)
    {
        var honest = drive.HonestAsync(package, 0).GetAwaiter().GetResult();
        switch (honest)
        {
            case ProofProfileMadeData made:
                made.EnvironmentFiles += 1;
                return made;
            case ProofChallengeExportData exported:
                exported.Export!.Sha256 = OTHER;
                return exported;
            case ProofCompiledExportData compiled when verification == ProofRunWords.STATEMENT_CHECK:
                compiled.CheckOutcome = ProofResultWords.STATEMENT_MISMATCH;
                compiled.CheckMessage = "the statement differs";
                compiled.AxiomsUsed = null;
                return compiled;
            case ProofCompiledExportData compiled:
                compiled.Export!.Sha256 = OTHER;
                return compiled;
            case ProofReplayModulesData:
                var batch = (ProofCompiledPackageData)package;
                var rows = batch.Batch.Select((index, place) => new ProofModuleRowData
                {
                    Index = index, Module = $"Sample.M{index}", Execution = ProofResultWords.COMPLETED, Outcome = place == 0 ? ProofResultWords.KERNEL_REJECTED : ProofResultWords.ACCEPTED,
                    ExitCode = place == 0 ? 1 : 0, Seconds = 1, PeakBytes = 1 << 18
                }).ToList();
                return drive.Replayed(batch, rows).GetAwaiter().GetResult();
            default:
                return ProofReplayDrive.Verified((ProofVerificationPackageData)package, ProofResultWords.KERNEL_REJECTED);
        }
    }

    private static List<string?> Alarms(JsonElement integrity)
    {
        return [.. integrity.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString())];
    }

    #endregion
}
