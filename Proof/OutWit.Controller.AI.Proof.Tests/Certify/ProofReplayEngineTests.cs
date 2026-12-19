using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// <c>ProofReplay</c> as it ships, through the engine's loader and the real Grid, on three in-process machines whose Lean
/// is stood in for (<see cref="ProofReplayHost"/>): each form certified, a step whose two copies disagree sent again to
/// three and settled, a refusal before the full stage, a cap over the ceilings, an answer lost in a fan-out, and a cancel.
/// Every document of a run that ends is held to its schema and to the others by the validator a lab holds them to.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofReplayEngineTests
{
    #region Constants

    private static readonly TimeSpan SOON = TimeSpan.FromSeconds(60);

    #endregion

    #region Fields

    private ProofReplayHost? m_host;

    #endregion

    #region TearDown

    [TearDown]
    public void TearDown()
    {
        m_host?.Dispose();
        m_host = null;
    }

    #endregion

    #region Honest Tests

    [TestCase(ProofRunWords.EXPORT, ProofStages.Full, "accepted complete", "two_kernels")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Both, "accepted complete", "two_kernels")]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Fast, "accepted partial fast_only", "one_kernel")]
    public async Task AnHonestReplayIsCertifiedTest(string form, ProofStages stages, string expected, string kernels)
    {
        var host = Start();
        var certificate = await host.RunAsync(await host.Drive.SubmitAsync(form), new ProofReplayOptionsData { Stages = stages });

        var dimensions = certificate.GetProperty("dimensions");
        var full = host.Sent("full").OfType<ProofVerificationPackageData>().Select(package => package.Verification);
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo(expected));
            Assert.That(dimensions.GetProperty("kernel_verification").GetProperty("result").GetString(), Is.EqualTo(kernels));
            Assert.That(dimensions.GetProperty("execution_integrity").GetProperty("result").GetString(), Is.EqualTo("two_machines"), "Grid bound every answer to its package");
            Assert.That(host.Sent("profile"), Is.Empty, "the check profile's revision needs no profile made");
            Assert.That(host.Sent("challenge"), Has.Count.EqualTo(1));
            Assert.That(full, Is.EquivalentTo(stages == ProofStages.Fast ? Array.Empty<string>() : [ProofResultWords.COMPARE, ProofResultWords.KERNEL]), "both kernels in one fan-out");
            Assert.That(host.Sent("modules"), Has.Count.EqualTo(stages == ProofStages.Full ? 0 : ProofReplayHost.MACHINES), "a batch for each machine the host counts");
            foreach (var round in ProofReplayStep.ROUNDS.Where(round => round.EndsWith(ProofReplayStep.AGAIN, StringComparison.Ordinal)))
                Assert.That(host.Sent(round), Is.Empty, $"nothing goes out again in '{round}'");

            foreach (var round in ProofReplayStep.ROUNDS)
                Assert.That(Spread(host, round), Has.All.EqualTo(Spread(ProofReplayStep.FIRST_COPIES)), $"every package of '{round}' on two machines");
        });
    }

    #endregion

    #region Dispute Tests

    /// <summary>The copy that disagrees answers first: a settlement that took the first answer would take it.</summary>
    [TestCase(ProofResultWords.COMPARE)]
    [TestCase(ProofResultWords.KERNEL)]
    public async Task ACopyThatDisagreesGoesFullAgainToThreeAndIsSettledTest(string verification)
    {
        var host = Start();
        host.Drive.Answer = (round, package, copy) => round == "full" && copy == 0 && package is ProofVerificationPackageData full && full.Verification == verification
            ? new ProofReplayDrive.Said(ProofReplayDrive.Verified(full, ProofResultWords.KERNEL_REJECTED))
            : null;

        var certificate = await host.RunAsync(await host.Drive.SubmitAsync());

        var summary = host.Documents[ProofReplayCertify.INTEGRITY].GetProperty("summary");
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"), "the answer two of three more machines gave stands");
            Assert.That(host.Sent("full again").OfType<ProofVerificationPackageData>().Select(package => package.Verification), Is.EqualTo(new[] { verification }));
            Assert.That(Spread(host, "full again"), Is.EqualTo(new[] { Spread(ProofReplayStep.AGAIN_COPIES) }), "on three machines");
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.EqualTo(1), "the copy that disagreed is counted");
            Assert.That(summary.GetProperty("disputes_resolved").GetInt32(), Is.EqualTo(1));
        });
    }

    #endregion

    #region Refusal Tests

    [TestCase("profile", ProofRunWords.COMPILED, false, ProofRunRefusals.PROFILE_UNAVAILABLE)]
    [TestCase("challenge", ProofRunWords.EXPORT, true, ProofRunRefusals.CHALLENGE_MISMATCH)]
    [TestCase("export", ProofRunWords.COMPILED, true, ProofRunRefusals.COMPILED_INVALID)]
    public async Task ARefusalBeforeTheFullStageEndsTheReplayThereTest(string step, string form, bool pinned, string code)
    {
        var host = Start();
        host.Drive.Answer = (round, package, copy) => (step, package) switch
        {
            ("profile", ProofProfileRequestData request) => new ProofReplayDrive.Said(new ProofProfileMadeData
            {
                Ticket = request.Ticket, FaultCode = ProofResultWords.PROFILE_UNAVAILABLE, FaultMessage = "the cache has no file of the revision"
            }),
            ("challenge", ProofChallengePackageData) => new ProofReplayDrive.Said(Differing(host.Drive, round, package, copy)),
            ("export", ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } compiled) => new ProofReplayDrive.Said(new ProofCompiledExportData
            {
                Ticket = compiled.Ticket, Execution = ProofResultWords.COMPLETED, Refusal = ProofCompiledWords.COMPILED_INVALID, Message = "the archive's entry is a link",
                ChallengeSha256 = compiled.Challenge!.Sha256
            }),
            _ => null
        };

        var certificate = await host.RunAsync(await host.Drive.SubmitAsync(form, pinned), Options(form));

        var after = ProofReplayStep.ALL.SkipWhile(each => each.Word != step).Skip(1).SelectMany(each => new[] { each.Word, each.Word + ProofReplayStep.AGAIN });
        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(code));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "a refused input, never a rejection");
            Assert.That(host.Sent(step), Has.Count.EqualTo(1), "the step was sent");
            foreach (var round in after)
                Assert.That(host.Sent(round), Is.Empty, $"nothing goes out in '{round}' after the refusal");
        });
    }

    [Test]
    public async Task AnExportWhoseCapsPassTheCeilingsIsRefusedBeforeTheFullStageTest()
    {
        var host = Start();
        host.Drive.Answer = (_, package, copy) =>
        {
            if (package is not ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED })
                return null;

            var exported = (ProofCompiledExportData)host.Drive.HonestAsync(package, copy).GetAwaiter().GetResult();
            exported.Export!.Bytes = 16L << 30;
            return new ProofReplayDrive.Said(exported);
        };

        var certificate = await host.RunAsync(await host.Drive.SubmitAsync(ProofRunWords.COMPILED), new ProofReplayOptionsData { Stages = ProofStages.Both });

        Assert.Multiple(() =>
        {
            Assert.That(Refusal(certificate), Is.EqualTo(ProofRunRefusals.CAP_OVER_CEILING));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED));
            Assert.That(host.Sent("export"), Has.Count.EqualTo(1));
            Assert.That(host.Sent("full"), Is.Empty, "a cap past the ceilings is refused, never cut down");
        });
    }

    #endregion

    #region Lost Tests

    /// <summary>The first answer of a round to reach a machine never comes back: its package is short and goes once more, to three.</summary>
    [TestCase("profile", ProofRunWords.COMPILED, false)]
    [TestCase("challenge", ProofRunWords.EXPORT, true)]
    [TestCase("export", ProofRunWords.COMPILED, true)]
    [TestCase("modules", ProofRunWords.COMPILED, true)]
    [TestCase("full", ProofRunWords.EXPORT, true)]
    public async Task AnAnswerLostInAFanOutIsSentAgainAndSettledTest(string lost, string form, bool pinned)
    {
        var host = Start();
        var gone = 0;
        host.Drive.Answer = (round, _, _) => round == lost && Interlocked.Exchange(ref gone, 1) == 0 ? new ProofReplayDrive.Said(null) : null;

        var certificate = await host.RunAsync(await host.Drive.SubmitAsync(form, pinned), Options(form));

        var summary = host.Documents[ProofReplayCertify.INTEGRITY].GetProperty("summary");
        Assert.Multiple(() =>
        {
            Assert.That(gone, Is.EqualTo(1), "an answer was lost");
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"), "three more machines gave the answer that was short");
            Assert.That(host.Sent(lost + ProofReplayStep.AGAIN), Has.Count.EqualTo(1), "the short package goes out once more");
            Assert.That(Spread(host, lost + ProofReplayStep.AGAIN), Is.EqualTo(new[] { Spread(ProofReplayStep.AGAIN_COPIES) }), "on three machines");
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.Zero, "a lost answer is no lie");
        });
    }

    #endregion

    #region Cancel Tests

    [TestCase("challenge", ProofRunWords.EXPORT)]
    [TestCase("export", ProofRunWords.COMPILED)]
    [TestCase("modules", ProofRunWords.COMPILED)]
    [TestCase("full", ProofRunWords.EXPORT)]
    public async Task ACancelInAFanOutEndsEverythingTest(string round, string form)
    {
        var host = Start();
        var (status, variables) = await host.CancelAsync(await host.Drive.SubmitAsync(form), round, SOON, Options(form));

        // The job ends on the host when it is cancelled there; the held copies end a moment later.
        SpinWait.SpinUntil(() => host.Engine.Nodes.Ended.Count == host.Engine.Nodes.Given.Count && !host.Engine.Temp.Left.Any(), SOON);

        var later = ProofReplayStep.ROUNDS.SkipWhile(each => each != round).Skip(1);
        Assert.Multiple(() =>
        {
            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(host.Sent(round), Is.Not.Empty, "the round was sent");
            foreach (var each in later)
                Assert.That(host.Sent(each), Is.Empty, $"nothing goes out in '{each}' after the cancel");

            Assert.That(host.Engine.Nodes.Ended.Count, Is.EqualTo(host.Engine.Nodes.Given.Count), "every copy a machine was given ended");
            Assert.That(host.Engine.Temp.Left, Is.Empty, "nothing of the run lies on the host's disk");
            foreach (var document in ProofReplayCertify.ALL)
                Assert.That(variables[document].Value, Is.Null.Or.EqualTo(Guid.Empty), $"no {document} of a run that did not end");
        });
        host.Engine.AssertNoLeak([status.Message]);
    }

    #endregion

    #region Tools

    /// <summary>A host whose machines are honest until a test says otherwise.</summary>
    private ProofReplayHost Start()
    {
        m_host = new ProofReplayHost();
        return m_host;
    }

    /// <summary>The options of a run of a form: the compiled form with both its stages.</summary>
    private static ProofReplayOptionsData Options(string form)
    {
        return form == ProofRunWords.COMPILED ? new ProofReplayOptionsData { Stages = ProofStages.Both } : new ProofReplayOptionsData();
    }

    /// <summary>For each package of a round, how many copies went out and to how many machines.</summary>
    private static IEnumerable<string> Spread(ProofReplayHost host, string round)
    {
        return host.Machines(round).Select(machines => $"{machines.Count} copies on {machines.Distinct().Count()} machines");
    }

    /// <summary>The spread of a package whose copies went to as many machines.</summary>
    private static string Spread(int copies)
    {
        return $"{copies} copies on {copies} machines";
    }

    /// <summary>The honest export of a challenge with a digest of its own for each copy: no two machines agree.</summary>
    private static ProofChallengeExportData Differing(ProofReplayDrive drive, string round, object package, int copy)
    {
        var exported = (ProofChallengeExportData)drive.HonestAsync(package, copy).GetAwaiter().GetResult();
        exported.Export!.Sha256 = ProofProfileSample.Digest(Encoding.UTF8.GetBytes($"{round} {copy}"));
        return exported;
    }

    private static string? Refusal(JsonElement certificate)
    {
        var refusal = certificate.GetProperty("refusal");
        return refusal.ValueKind == JsonValueKind.Null ? null : refusal.GetProperty("code").GetString();
    }

    #endregion
}
