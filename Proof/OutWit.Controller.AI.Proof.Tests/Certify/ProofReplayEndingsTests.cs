using System.Text.Json;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// How a <c>replay</c> ends when its copies do not simply agree: a copy short of an answer is sent again and settled
/// by the others; two copies that crashed alike are the package's fault, sent nowhere again and never a lie; a package
/// no machine can hold gives a valid certificate that did not complete; the kernels or the stages that settle opposite
/// answers are alarms and never a rejection; a refusal of the statement check ends the compiled form before any kernel;
/// and a platform that binds no answer to its package completes, claiming no two machines.
/// </summary>
[TestFixture]
public sealed class ProofReplayEndingsTests
{
    #region Repair Tests

    [TestCase(null)]
    [TestCase(ProofResultWords.MEMORY_INSUFFICIENT)]
    public async Task ACopyShortOfAnAnswerIsSentAgainAndSettledTest(string? fault)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (word, package, copy) => word == "full" && copy == 0 && package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } full
            ? new ProofReplayDrive.Said(fault is null ? null : Faulted(full, fault))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var summary = (await drive.DocumentAsync("integrity")).GetProperty("summary");
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"), "three more machines gave the answer that was short");
            Assert.That(drive.Sent["full again"].OfType<ProofVerificationPackageData>().Select(package => package.Verification), Is.EqualTo(new[] { ProofResultWords.COMPARE }));
            Assert.That(summary.GetProperty("repairs").GetInt32(), Is.EqualTo(1));
            Assert.That(summary.GetProperty("repairs_by_reason").GetProperty(fault ?? ProofRunRefusals.NO_ANSWER).GetInt32(), Is.EqualTo(1));
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.Zero, "a copy without an answer is no lie");
            Assert.That(Messages(certificate), Has.None.StartsWith("No machine of the group"), "a machine of the group held it");
        });
    }

    [Test]
    public async Task TwoCopiesThatCrashedAlikeAreThePackagesFaultTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (word, package, _) => word == "full" && package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } full
            ? new ProofReplayDrive.Said(ProofReplayDrive.Failed(full, ProofResultWords.CRASHED, "stack overflow in the elaborator"))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var summary = (await drive.DocumentAsync("integrity")).GetProperty("summary");
        Assert.Multiple(() =>
        {
            Assert.That(drive.Sent["full again"], Is.Empty, "it would crash so again: no machine is asked");
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "no answer, never a rejection");
            Assert.That(certificate.GetProperty("execution").GetString(), Is.EqualTo(ProofResultWords.CRASHED));
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.Zero, "a crash is never a lie");
            Assert.That(summary.GetProperty("repairs").GetInt32(), Is.Zero);
        });
    }

    // Two copies of a batch, in each the module whose checker crashed: the same one is the package's fault, another one may be the machines'.
    [TestCase(0, 0, 0)]
    [TestCase(0, 1, 1)]
    public async Task ABatchIsSentAgainUnlessTheSameModuleEndedAlikeTest(int first, int second, int again)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (word, package, copy) =>
        {
            if (word != "modules" || package is not ProofCompiledPackageData batch || batch.Batch[0] != 0)
                return null;

            var rows = batch.Batch.Select((index, place) => place == (copy == 0 ? first : second)
                ? new ProofModuleRowData { Index = index, Module = $"Sample.M{index}", Execution = ProofResultWords.CRASHED, Outcome = ProofResultWords.UNDETERMINED, ExitCode = 134 }
                : Row(index, ProofResultWords.ACCEPTED)).ToList();
            var replayed = drive.Replayed(batch, rows).GetAwaiter().GetResult();
            var aggregate = ProofCompiledTaskReplay.Aggregate(batch, [], rows);
            replayed.Execution = aggregate.Execution;
            replayed.Message = aggregate.Message;
            return new ProofReplayDrive.Said(replayed);
        };
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED), new ProofReplayOptionsData { Stages = ProofStages.Fast });

        Assert.That(drive.Sent["modules again"], Has.Count.EqualTo(again));
    }

    [Test]
    public async Task TwoCopiesThatCrashedOtherwiseAreSentAgainTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (word, package, copy) => word == "full" && package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } full
            ? new ProofReplayDrive.Said(ProofReplayDrive.Failed(full, ProofResultWords.CRASHED, copy == 0 ? "stack overflow in the elaborator" : "segmentation fault"))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(drive.Sent["full again"], Has.Count.EqualTo(1), "copies that ended otherwise may be the machines'");
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("accepted complete"));
        });
    }

    #endregion

    #region Plan Tests

    [TestCase("challenge")]
    [TestCase("export")]
    [TestCase("modules")]
    [TestCase("full")]
    [TestCase("full again")]
    public async Task ARoundWhosePackagesNeverReachedTheScriptEndsTheRunTest(string word)
    {
        using var drive = new ProofReplayDrive { Unsent = word };
        drive.Answer = (round, _, copy) => word == "full again" && round == "full" && copy == 0 ? new ProofReplayDrive.Said(null) : null;
        var submission = await drive.SubmitAsync(ProofRunWords.COMPILED);

        var fault = Assert.ThrowsAsync<InvalidOperationException>(() => drive.RunAsync(submission, new ProofReplayOptionsData { Stages = ProofStages.Both }))!;

        Assert.That(fault.Message, Does.Contain($"'{word}'").And.Contain("its plan makes"), "not a certificate about what never ran");
    }

    #endregion

    #region Incomplete Tests

    [TestCase(ProofRunWords.COMPILED, "export", 0)]
    [TestCase(ProofRunWords.COMPILED, "export", 12_000)]
    [TestCase(ProofRunWords.EXPORT, ProofResultWords.COMPARE, 0)]
    [TestCase(ProofRunWords.EXPORT, ProofResultWords.KERNEL, 0)]
    public async Task APackageNoMachineCanHoldGivesAnIncompleteCertificateTest(string form, string verification, int memoryCapMb)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package switch
        {
            ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } compiled when verification == "export" =>
                new ProofReplayDrive.Said(new ProofCompiledExportData { Ticket = compiled.Ticket, FaultCode = ProofResultWords.MEMORY_INSUFFICIENT, FaultMessage = "13.9 GiB are needed" }),
            ProofVerificationPackageData full when full.Verification == verification => new ProofReplayDrive.Said(Faulted(full, ProofResultWords.MEMORY_INSUFFICIENT)),
            _ => null
        };
        var options = memoryCapMb > 0 ? new ProofReplayOptionsData { MemoryCapMb = memoryCapMb, WallCapMinutes = 60 } : new ProofReplayOptionsData();
        await drive.RunAsync(await drive.SubmitAsync(form), options);

        var certificate = await ProofReplayRunTests.Certified(drive);
        var summary = (await drive.DocumentAsync("integrity")).GetProperty("summary");
        var word = verification == "export" ? ProofResultWords.EXPORT_COMPILED : verification;

        // A package with a cap (the full stage's, or the job's own) states the cap; one without states what its work needs.
        var sentence = (verification, memoryCapMb) switch
        {
            ("export", 0) => ProofSentences.UnheldNeed(word, ProofCompiledExportRequest.DEFAULT_SHARE),
            ("export", _) => ProofSentences.Unheld(word, (long)memoryCapMb << 20),
            _ => ProofSentences.Unheld(word, drive.Sent["full"].OfType<ProofVerificationPackageData>().Single(package => package.Verification == verification).Caps.MemoryBytes)
        };
        Assert.Multiple(() =>
        {
            Assert.That(Messages(certificate), Does.Contain(sentence), "the certificate says which verification no machine could hold, and its memory");
            Assert.That(Messages(certificate).Count(message => message.StartsWith("No machine of the group", StringComparison.Ordinal)), Is.EqualTo(1));

            // Nanoda's acceptance alone is no certificate; compare's alone is one, on one kernel.
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo(verification == ProofResultWords.KERNEL ? "accepted partial one_kernel" : "undetermined complete"));
            Assert.That(certificate.GetProperty("execution").GetString(), Is.EqualTo(ProofResultWords.UNAVAILABLE), "the run did not complete");
            Assert.That(summary.GetProperty("node_faults_by_code").GetProperty(ProofResultWords.MEMORY_INSUFFICIENT).GetInt32(), Is.EqualTo(5), "two copies, then three more");
            Assert.That(summary.GetProperty("lies").GetInt32(), Is.Zero);
            if (verification == "export")
                Assert.That(drive.Sent["full"], Is.Empty, "nothing after the export without it");
        });
    }

    #endregion

    #region Combination Tests

    [Test]
    public async Task LeansRejectionBesideNanodasAcceptanceIsNeverARejectionTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } full
            ? new ProofReplayDrive.Said(ProofReplayDrive.Verified(full, ProofResultWords.KERNEL_REJECTED))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var alarms = Alarms(await drive.DocumentAsync("integrity"));
        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "the kernels disagree: no answer");
            Assert.That(alarms, Does.Contain(ProofRunWords.KERNELS_DISAGREE));
            Assert.That(KernelVerification(certificate), Is.EqualTo(ProofRunWords.DISAGREE), "Lean's kernel alone rejected: the kernels disagree");
        });
    }

    [Test]
    public async Task NanodasRejectionBesideLeansAcceptanceIsNoCertificateTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofVerificationPackageData { Verification: ProofResultWords.KERNEL } full
            ? new ProofReplayDrive.Said(ProofReplayDrive.Verified(full, ProofResultWords.KERNEL_REJECTED))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var alarms = Alarms(await drive.DocumentAsync("integrity"));
        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.Not.EqualTo(ProofResultWords.ACCEPTED));
            Assert.That(alarms, Does.Contain(ProofRunWords.KERNELS_DISAGREE));
            Assert.That(KernelVerification(certificate), Is.EqualTo(ProofRunWords.REJECTED), "nanoda's rejection of what compare accepted stays a rejection");
        });
    }

    [Test]
    public async Task AFastRejectionBesideAnAcceptedFullStageIsTheStagesDisagreeingTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofCompiledPackageData { Verification: ProofResultWords.FAST } batch && batch.Batch[0] == 0
            ? new ProofReplayDrive.Said(drive.Replayed(batch, [.. batch.Batch.Select(index => Row(index, index == 0 ? ProofResultWords.KERNEL_REJECTED : ProofResultWords.ACCEPTED))]).GetAwaiter().GetResult())
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED), new ProofReplayOptionsData { Stages = ProofStages.Both });

        var certificate = await ProofReplayRunTests.Certified(drive);
        var alarms = Alarms(await drive.DocumentAsync("integrity"));
        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "opposite answers: no certificate");
            Assert.That(certificate.GetProperty("stages").GetProperty("fast").GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.KERNEL_REJECTED));
            Assert.That(alarms, Does.Contain(ProofRunWords.STAGES_DISAGREE));
        });
    }

    [TestCase(ProofStages.Full)]
    [TestCase(ProofStages.Fast)]
    [TestCase(ProofStages.Both)]
    public async Task ARefusalOfTheStatementCheckEndsTheCompiledFormBeforeAnyKernelTest(ProofStages stages)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, copy) => package is ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } compiled
            ? new ProofReplayDrive.Said(Refused((ProofCompiledExportData)drive.HonestAsync(compiled, copy).GetAwaiter().GetResult()))
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED), new ProofReplayOptionsData { Stages = stages });

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(drive.Sent["modules"], Is.Empty, "no batch is sent after the refusal");
            Assert.That(drive.Sent["full"], Is.Empty, "no kernel runs after the refusal");
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("statement_mismatch complete"));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("statement_integrity").GetProperty("checked_by").GetString(), Is.EqualTo(ProofRunWords.STATEMENT_CHECK));
        });
    }

    [Test]
    public async Task APassOfTheStatementCheckClaimsNothingUnderTheFullStageTest()
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofVerificationPackageData full
            ? new ProofReplayDrive.Said(Faulted(full, ProofResultWords.MEMORY_INSUFFICIENT))
            : null;
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED));

        var certificate = await ProofReplayRunTests.Certified(drive);
        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("inputs").GetProperty("export").GetProperty("statement_check").GetProperty("outcome").GetString(), Is.EqualTo("passed"));
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.UNDETERMINED), "the full stage is the job's: without it nothing is claimed");
        });
    }

    #endregion

    #region Binding Tests

    [Test]
    public async Task AnswersBoundToNoPackageCompleteWithoutTwoMachinesTest()
    {
        using var drive = new ProofReplayDrive { Bound = false };
        await drive.RunAsync(await drive.SubmitAsync());

        var certificate = await ProofReplayRunTests.Certified(drive);
        var alarms = Alarms(await drive.DocumentAsync("integrity"));
        Assert.Multiple(() =>
        {
            Assert.That(certificate.GetProperty("outcome").GetString(), Is.EqualTo(ProofResultWords.ACCEPTED), "the answers still settle");
            Assert.That(certificate.GetProperty("assurance_reasons").EnumerateArray().Select(reason => reason.GetString()), Does.Contain(ProofRunWords.UNBOUND));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("execution_integrity").GetProperty("result").GetString(), Is.Not.EqualTo("two_machines"),
                "nothing says the copies ran on two machines");
            Assert.That(alarms, Does.Contain(ProofRunWords.NOT_BOUND));
        });
    }

    #endregion

    #region Tools

    private static List<string> Messages(JsonElement certificate)
    {
        return [.. certificate.GetProperty("messages").EnumerateArray().Select(message => message.GetString()!)];
    }

    private static string? KernelVerification(JsonElement certificate)
    {
        return certificate.GetProperty("dimensions").GetProperty("kernel_verification").GetProperty("result").GetString();
    }

    private static ProofVerificationResultData Faulted(ProofVerificationPackageData package, string fault)
    {
        return new ProofVerificationResultData { Verification = package.Verification, Ticket = package.Ticket, FaultCode = fault, FaultMessage = "the machine cannot hold it" };
    }

    private static ProofCompiledExportData Refused(ProofCompiledExportData honest)
    {
        honest.CheckOutcome = ProofResultWords.STATEMENT_MISMATCH;
        honest.CheckMessage = "the statement of sum_true differs from the challenge's";
        honest.AxiomsUsed = null;
        return honest;
    }

    private static ProofModuleRowData Row(int index, string outcome)
    {
        return new ProofModuleRowData
        {
            Index = index, Module = $"Sample.M{index}", Execution = ProofResultWords.COMPLETED, Outcome = outcome, ExitCode = outcome == ProofResultWords.ACCEPTED ? 0 : 1, Seconds = 1,
            PeakBytes = 1 << 18
        };
    }

    private static List<string?> Alarms(JsonElement integrity)
    {
        return [.. integrity.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString())];
    }

    #endregion
}
