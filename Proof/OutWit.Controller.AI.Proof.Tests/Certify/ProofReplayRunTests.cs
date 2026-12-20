using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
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

    /// <summary>
    /// The copies audit the axioms of the whole export in the one pass of the pre-check, which keeps no theorem's own
    /// closure: no theorem's own axioms are claimed, and the union stands in the axiom integrity.
    /// </summary>
    [TestCase(ProofRunWords.EXPORT, ProofStages.Full)]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Fast)]
    public async Task NoTheoremsOwnAxiomsAreClaimedTest(string form, ProofStages stages)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(form), new ProofReplayOptionsData { Stages = stages });
        var certificate = await Certified(drive);

        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("claim").GetProperty("theorems").EnumerateArray().Select(theorem => theorem.GetProperty("axioms").ValueKind),
                Is.All.EqualTo(System.Text.Json.JsonValueKind.Null));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("axiom_integrity").GetProperty("used").EnumerateArray().Select(axiom => axiom.GetString()),
                Is.EqualTo(ProofAxioms.Canonical(ProofAxioms.STANDARD)), "the union the copies audited");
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

    // The kernels a run ran, as its provenance names them: those of the stages it was asked for, and no other.
    [TestCase(ProofRunWords.EXPORT, ProofStages.Full, "lake comparator, nanoda_bin")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Fast, "leanchecker")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Both, "leanchecker, lake comparator, nanoda_bin")]
    public async Task TheProvenanceNamesTheKernelsThatRanTest(string form, ProofStages stages, string programs)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(form), new ProofReplayOptionsData { Stages = stages });
        await Certified(drive);

        var kernels = (await drive.DocumentAsync("provenance")).GetProperty("kernels").EnumerateArray().Select(kernel => kernel.GetProperty("program").GetString());
        Assert.That(string.Join(", ", kernels), Is.EqualTo(programs));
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

    [Test]
    public async Task AChallengeThatDefinesNotationIsCertifiedWithTheSentenceThatSaysSoTest()
    {
        const string text = "module\n\npublic import Mathlib\n\n@[expose] public section\n\nnotation3 \"dist_{\" x \"}\" => x\n\ntheorem sum_true : dist_{True} := sorry\n";
        using var notation = new ProofReplayDrive();
        await notation.RunAsync(await notation.SubmitAsync(change: (_, challenge) =>
            challenge["modules"] = new[] { new Dictionary<string, object?> { ["name"] = "Sample.Challenge", ["text"] = text } }));
        using var plain = new ProofReplayDrive();
        await plain.RunAsync(await plain.SubmitAsync());

        var defines = Messages(await Certified(notation));
        var reads = Messages(await Certified(plain));
        Assert.Multiple(() =>
        {
            Assert.That(defines.Take(2), Is.EqualTo(new[] { ProofSentences.DECLARED, ProofSentences.NOTATION }), "directly behind the declared source");
            Assert.That(reads, Does.Not.Contain(ProofSentences.NOTATION), "a challenge without notation of its own");
        });
    }

    #endregion

    #region Tools

    private static List<string?> Messages(JsonElement certificate)
    {
        return [.. certificate.GetProperty("messages").EnumerateArray().Select(message => message.GetString())];
    }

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
