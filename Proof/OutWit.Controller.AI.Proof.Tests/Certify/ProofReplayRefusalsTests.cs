using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The inputs a <c>replay</c> refuses before any kernel, each a valid certificate of its own: a revision every machine
/// finds outside Mathlib's cache, a challenge whose exports differ on every machine, and a compiled form's export whose
/// caps pass the ceilings. Nothing is sent after the refusal; the outcome is <c>undetermined</c>, never a rejection.
/// </summary>
[TestFixture]
public sealed class ProofReplayRefusalsTests
{
    #region Refusal Tests

    [Test]
    public async Task ARevisionMathlibsCacheLacksIsRefusedTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofProfileRequestData request
            ? new ProofReplayDrive.Said(new ProofProfileMadeData { Ticket = request.Ticket, FaultCode = ProofResultWords.PROFILE_UNAVAILABLE, FaultMessage = "the cache has no file of the revision" })
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, pinned: false));

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(ProofRunRefusals.PROFILE_UNAVAILABLE));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED));
            Assert.That(drive.Sent["challenge"], Is.Empty, "nothing is sent without the revision's profile");
        });
    }

    [TestCase(ProofNodeFaults.DEEP, "too deep on this machine")]
    [TestCase(ProofNodeFaults.DEEP_JOB, "too deep on this machine")]
    [TestCase(ProofNodeFaults.NO_GIT, "git is not on this machine")]
    [TestCase(ProofNodeFaults.GIT, "could not get the pinned portable one ready")]
    [TestCase(ProofNodeFaults.NO_CURL, "curl is not on this machine")]
    public async Task AProfileNoMachineCouldMakeForALackOfItsOwnSaysSoTest(string sentence, string words)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofProfileRequestData request
            ? new ProofReplayDrive.Said(new ProofProfileMadeData { Ticket = request.Ticket, FaultCode = ProofResultWords.PROFILE_UNAVAILABLE, FaultMessage = sentence })
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, pinned: false));

        var refusal = (await ProofReplayRunTests.Certified(drive)).GetProperty("refusal");
        Assert.Multiple(() =>
        {
            Assert.That(refusal.GetProperty("code").GetString(), Is.EqualTo(ProofRunRefusals.PROFILE_UNAVAILABLE));
            Assert.That(refusal.GetProperty("message").GetString(), Does.Contain(words).And.Not.Contain("cache lacks"), "nothing is known of the revision");
        });
    }

    [Test]
    public async Task MachinesThatLackedDifferentThingsSayEachOnceTest()
    {
        var sentences = new[] { ProofNodeFaults.NO_GIT, ProofNodeFaults.DEEP_JOB, ProofNodeFaults.NO_GIT, ProofNodeFaults.DEEP, ProofNodeFaults.DEEP };
        using var drive = new ProofReplayDrive();
        var asked = 0;
        drive.Answer = (_, package, _) => package is ProofProfileRequestData request
            ? new ProofReplayDrive.Said(new ProofProfileMadeData
            {
                Ticket = request.Ticket, FaultCode = ProofResultWords.PROFILE_UNAVAILABLE, FaultMessage = sentences[(Interlocked.Increment(ref asked) - 1) % sentences.Length]
            })
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, pinned: false));

        var refusal = (await ProofReplayRunTests.Certified(drive)).GetProperty("refusal");
        Assert.That(refusal.GetProperty("message").GetString(), Is.EqualTo($"No machine could make the revision's profile: {ProofNodeFaults.DEEP}; {ProofNodeFaults.NO_GIT}."));
    }

    [Test]
    public async Task ChallengeExportsThatDifferOnEveryMachineAreRefusedTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (word, package, copy) =>
        {
            if (package is not ProofChallengePackageData)
                return null;

            var exported = (ProofChallengeExportData)drive.HonestAsync(package, copy).GetAwaiter().GetResult();
            exported.Export!.Sha256 = ProofProfileSample.Digest(Encoding.UTF8.GetBytes($"{word} {copy}"));
            return new ProofReplayDrive.Said(exported);
        };
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var alarms = Alarms(await drive.DocumentAsync("integrity"));
        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(ProofRunRefusals.CHALLENGE_MISMATCH));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED));
            Assert.That(drive.Sent["full"], Is.Empty, "no kernel runs without the challenge's export");
            Assert.That(alarms, Does.Contain(ProofRunWords.CHALLENGE_EXPORT_DISAGREE));
        });
    }

    [Test]
    public async Task AnExportWhoseCapsPassTheCeilingsIsRefusedBeforeTheFullStageTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, copy) =>
        {
            if (package is not ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED })
                return null;

            var exported = (ProofCompiledExportData)drive.HonestAsync(package, copy).GetAwaiter().GetResult();
            exported.Export!.Bytes = 16L << 30;
            return new ProofReplayDrive.Said(exported);
        };
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED));

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(ProofRunRefusals.CAP_OVER_CEILING));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED));
            Assert.That(drive.Sent["full"], Is.Empty, "a cap past the ceilings is refused, never cut down");
        });
    }

    [TestCase(ProofCompiledWords.COMPILED_INVALID, ProofRunRefusals.COMPILED_INVALID)]
    [TestCase(ProofCompiledWords.COMPILED_MISMATCH, ProofRunRefusals.COMPILED_INVALID)]
    [TestCase(ProofCompiledEndings.LOAD_ERROR, ProofRunRefusals.LOAD_ERROR)]
    public async Task CompiledFilesTheNodesRefuseAreRefusedBeforeAnyKernelTest(string said, string code)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } compiled
            ? new ProofReplayDrive.Said(new ProofCompiledExportData
            {
                Ticket = compiled.Ticket, Execution = ProofResultWords.COMPLETED, Refusal = said, Message = "the archive's entry is a link", ChallengeSha256 = compiled.Challenge!.Sha256
            })
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED));

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(code), "an archive the nodes refuse is compiled_invalid; a file Lean could not load, load_error");
            Assert.That(certificate.GetProperty("refusal").GetProperty("where").GetString(), Is.EqualTo(ProofRunRefusals.FILES));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "a refused input, never a rejection");
            Assert.That(drive.Sent["full"], Is.Empty, "no kernel runs on files the nodes refused");
        });
    }

    [TestCase(ProofExportCodes.THEOREM_MISSING)]
    [TestCase(ProofExportCodes.JSON_INVALID)]
    public async Task AnExportThePrecheckRefusesIsRefusedBeforeAnyKernelTest(string code)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofVerificationPackageData full ? new ProofReplayDrive.Said(ProofReplayDrive.Verified(full, ProofResultWords.UNDETERMINED, code)) : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(code));
            Assert.That(certificate.GetProperty("refusal").GetProperty("where").GetString(), Is.EqualTo("precheck"));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "a refused input, never a rejection");
        });
    }

    #endregion

    #region Tools

    private static string? Refusal(JsonElement certificate)
    {
        var refusal = certificate.GetProperty("refusal");
        return refusal.ValueKind == JsonValueKind.Null ? null : refusal.GetProperty("code").GetString();
    }

    private static List<string?> Alarms(JsonElement integrity)
    {
        return [.. integrity.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString())];
    }

    #endregion
}
