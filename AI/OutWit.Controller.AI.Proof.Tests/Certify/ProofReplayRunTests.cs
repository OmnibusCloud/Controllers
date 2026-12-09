using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// A <c>replay</c> through the server's activities with machines the test answers for (<see cref="ProofReplayDrive"/>):
/// each form and each <c>stages</c> to its certificate, the revision's profile made and settled, and every document held
/// to its schema and to the others by the validator a lab holds them to.
/// </summary>
[TestFixture]
public sealed class ProofReplayRunTests
{
    #region Honest Tests

    [TestCase(ProofRunWords.EXPORT, ProofStages.Full, "accepted complete", "two_kernels")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Full, "accepted complete", "two_kernels")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Both, "accepted complete", "two_kernels")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Fast, "accepted partial fast_only", "one_kernel")]
    public async Task AnHonestRunIsCertifiedTest(string form, ProofStages stages, string expected, string kernels)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(form), new ProofReplayOptionsData { Stages = stages });
        var certificate = await Certified(drive);

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo(expected));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("kernel_verification").GetProperty("result").GetString(), Is.EqualTo(kernels));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("execution_integrity").GetProperty("result").GetString(), Is.EqualTo("two_machines"));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("statement_integrity").GetProperty("checked_by").GetString(),
                Is.EqualTo(stages == ProofStages.Fast ? "statement_check" : "compare"));
        });
    }

    [Test]
    public async Task AnotherRevisionMakesAndSettlesItsProfileFirstTest()
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, pinned: false));
        var certificate = await Certified(drive);

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"));
            Assert.That(drive.Sent["profile"], Has.Count.EqualTo(1), "one package of the profile, to two machines");
            Assert.That(certificate.GetProperty("versions").GetProperty("profile").GetProperty("machines_agreed").GetInt32(), Is.EqualTo(2));
            Assert.That(drive.Sent["challenge"].OfType<ProofChallengePackageData>().Single().Profile, Is.Not.Null, "the challenge names the settled profile");
        });
    }

    [Test]
    public async Task TheFastStageGoesInBatchesAcrossTheWidthTest()
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED, modules: 10), new ProofReplayOptionsData { Stages = ProofStages.Fast }, machines: 4);

        var batches = drive.Sent["modules"].OfType<ProofCompiledPackageData>().Select(package => package.Batch).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(batches.Select(batch => batch.Count), Is.EqualTo(new[] { 3, 3, 2, 2 }), "a batch a machine, sizes within one");
            Assert.That(batches.SelectMany(batch => batch), Is.EqualTo(Enumerable.Range(0, 10)), "every module once, in the manifest's order");
        });
    }

    #endregion

    #region Tools

    /// <summary>The certificate of a drive's run, every document held to its schema and to the others.</summary>
    internal static async Task<JsonElement> Certified(ProofReplayDrive drive)
    {
        var documents = new Dictionary<string, JsonElement>();
        foreach (var word in ProofReplayCertify.ALL)
            documents[word] = await drive.DocumentAsync(word);

        return ProofReplayHeld.Hold(documents);
    }

    #endregion
}
