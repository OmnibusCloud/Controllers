using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Confirm;

/// <summary>
/// One confirmation without Lean (the stand-in of <see cref="ProofConfirmFake"/>): the comparator is
/// run on both exports with a configuration of the theorem and the policy's axioms and no other
/// kernel, in a cleared environment whose path holds the toolchain and the tools; its ending is
/// read by the pinned table, and its message is kept without a folder of the machine. Before it
/// runs, both exports are held to their records: another size, another digest, an export the
/// pre-check refuses, a challenge's export of another policy and a missing file are refusals of the
/// input, the comparator never started; so are a cancel and a machine that can never hold it.
/// </summary>
[TestFixture]
public sealed class ProofConfirmRunTests
{
    #region Ending Tests

    [Test]
    public void AnAcceptanceIsConfirmedTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var request = fake.Request();

        var result = Run(fake, request);

        Assert.Multiple(() =>
        {
            Assert.That(result.Result, Is.EqualTo(ProofRunWords.CONFIRMED));
            Assert.That(result.Code, Is.Empty);
            Assert.That(result.Outcome, Is.EqualTo(ProofResultWords.ACCEPTED));
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.COMPLETED));
            Assert.That(result.Refusal, Is.Empty);
            Assert.That(result.Message, Is.EqualTo(ProofConfirmEndings.OKAY));
            Assert.That(result.Key, Is.EqualTo(ProofConfirmPolicy.STANDARD.ConfirmationKey(ProofConfirmFake.CHALLENGE_KEY, request.Solution.Sha256)));
            Assert.That(result.SolutionSha256, Is.EqualTo(request.Solution.Sha256), "the input digests as read");
            Assert.That(result.ChallengeSha256, Is.EqualTo(request.Challenge.Sha256));
            Assert.That(result.ExitCode, Is.EqualTo(0));
        });
    }

    [TestCase("statement", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("constant", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("missing", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("part", ProofResultWords.STATEMENT_MISMATCH)]
    [TestCase("axiom", ProofResultWords.AXIOMS_REFUSED)]
    [TestCase("native", ProofResultWords.AXIOMS_REFUSED)]
    [TestCase("kernel", ProofResultWords.KERNEL_REJECTED)]
    [TestCase("dependency", ProofResultWords.KERNEL_REJECTED)]
    public void TheComparatorsRefusalIsARefusedConfirmationWithItsReasonTest(string fixture, string code)
    {
        using var fake = new ProofConfirmFake();
        fake.Orders(fixture);

        var result = Run(fake, fake.Request());

        Assert.Multiple(() =>
        {
            Assert.That(result.Result, Is.EqualTo(ProofRunWords.REFUSED));
            Assert.That(result.Code, Is.EqualTo(code));
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.COMPLETED));
        });
    }

    [TestCase("truncated", ProofResultWords.CRASHED)]
    [TestCase("kind", ProofResultWords.CRASHED)]
    [TestCase("no-theorem", ProofResultWords.CRASHED)]
    [TestCase("policy", ProofResultWords.UNSUPPORTED)]
    [TestCase("native-named", ProofResultWords.UNSUPPORTED)]
    [TestCase("primitive", ProofResultWords.UNSUPPORTED)]
    [TestCase("tools", ProofResultWords.UNSUPPORTED)]
    public void AnEndingWithoutAVerdictIsNoAnswerTest(string fixture, string execution)
    {
        using var fake = new ProofConfirmFake();
        fake.Orders(fixture);

        var result = Run(fake, fake.Request());

        Assert.Multiple(() =>
        {
            Assert.That(result.Result, Is.Empty, "neither confirmed nor refused");
            Assert.That(result.Code, Is.Empty);
            Assert.That(result.Execution, Is.EqualTo(execution));
            Assert.That(result.Outcome, Is.EqualTo(ProofResultWords.UNDETERMINED));
        });
    }

    [Test]
    public void TheComparatorJudgesBothExportsUnderThePolicyTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var policy = ProofConfirmPolicy.Of(["Acme.ax", "sorryAx", "propext", "Quot.sound", "Classical.choice"], false);

        Run(fake, fake.Request(policy));
        var configuration = fake.Configuration();
        var environment = fake.Environment();

        Assert.Multiple(() =>
        {
            Assert.That(fake.Arguments(), Is.EqualTo(new[]
            {
                "comparator", "--config", Path.Combine(fake.WorkFolder, ProofConfirmRun.CONFIG), "--challenge-from-export", fake.ChallengePath,
                "--solution-from-export", fake.SolutionPath, "--inadvisably-no-sandbox"
            }));
            Assert.That(configuration.GetProperty("theorem_names").EnumerateArray().Select(name => name.GetString()), Is.EqualTo(new[] { ProofConfirmFake.THEOREM }));
            Assert.That(configuration.GetProperty("permitted_axioms").EnumerateArray().Select(name => name.GetString()),
                Is.EqualTo(new[] { "propext", "Quot.sound", "Classical.choice", "Acme.ax" }), "the policy's axioms, sorryAx never");
            Assert.That(configuration.GetProperty("enable_nanoda").GetBoolean(), Is.False, "Lean's own kernel only");
            Assert.That(environment["PATH"].Split(Path.PathSeparator), Is.EqualTo(new[] { fake.Setup.Bin, fake.Tools }), "the toolchain, then the tools, and nothing of the machine's path");
            Assert.That(environment[ProofLeanEnvironment.LEAN_SYSROOT], Is.EqualTo(fake.Setup.Root));
            Assert.That(environment, Does.Not.ContainKey(ProofLeanEnvironment.LEAN_PATH), "it imports nothing");
            Assert.That(environment["HOME"], Is.EqualTo(fake.WorkFolder));
        });
    }

    [Test]
    public void TheMessageIsKeptWithoutAFolderOfTheMachineTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders([], $"error: `lake comparator --challenge-from-export`: '{fake.WorkFolder}{Path.DirectorySeparatorChar}missing.ndjson' does not exist\n", 2);

        var result = Run(fake, fake.Request());

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.UNSUPPORTED));
            Assert.That(result.Message, Does.Contain("<item>").And.Not.Contain(fake.Folder));
        });
    }

    [Test]
    public void AComparatorThatCannotStartIsUnsupportedTest()
    {
        using var fake = new ProofConfirmFake();
        var setup = new ProofLeanSetup { Root = fake.Setup.Root, Comparator = Path.Combine(fake.Folder, "no-such-program"), Tools = fake.Setup.Tools };

        var result = ProofConfirmRun.Run(setup, fake.Request(), ProofDegreeFake.Roomy());

        Assert.That((result.Execution, result.Outcome, result.Result), Is.EqualTo((ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, "")));
    }

    #endregion

    #region Input Tests

    [Test]
    public void ACandidatesExportOfAnotherSizeIsRefusedBeforeTheComparatorTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var stated = ProofConfirmFake.Export(fake.SolutionPath, [.. fake.SolutionBytes, (byte)'\n']);

        var result = Run(fake, fake.Request(solution: stated));

        AssertRefused(fake, result, ProofRunRefusals.EXPORT_SIZE_MISMATCH);
    }

    [Test]
    public void ACandidatesExportOfAnotherDigestIsRefusedBeforeTheComparatorTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var other = (byte[])fake.SolutionBytes.Clone();
        other[^2] ^= 1;
        var stated = ProofConfirmFake.Export(fake.SolutionPath, other);

        var result = Run(fake, fake.Request(solution: stated));

        AssertRefused(fake, result, ProofRunRefusals.EXPORT_DIGEST_MISMATCH);
        Assert.That(result.SolutionSha256, Is.EqualTo(ProofConfirmFake.Export(fake.SolutionPath, fake.SolutionBytes).Sha256), "the digest as read");
    }

    [Test]
    public void ACandidatesExportThePrecheckRefusesIsRefusedWithItsCodeTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var cut = fake.SolutionBytes[..^1];
        File.WriteAllBytes(fake.SolutionPath, cut);

        // A checker that returned a cut export with the digests of what it cut: the records hold, the structure does not.
        var result = Run(fake, fake.Request(solution: ProofConfirmFake.Export(fake.SolutionPath, cut)));

        AssertRefused(fake, result, ProofExportCodes.JSON_INVALID);
        Assert.That(result.Message, Does.StartWith("the pre-check refused the candidate's export: json_invalid"));
    }

    [Test]
    public void AnExportWithoutTheTheoremIsRefusedByThePrecheckTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");

        var result = Run(fake, fake.Request(theorem: "not_there"));

        AssertRefused(fake, result, ProofExportCodes.THEOREM_MISSING);
    }

    [Test]
    public void AChallengesExportThatIsNotItsRecordIsRefusedTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var other = (byte[])fake.ChallengeBytes.Clone();
        other[0] ^= 1;

        var digest = Run(fake, fake.Request(challenge: ProofConfirmFake.Export(fake.ChallengePath, other)));
        var size = Run(fake, fake.Request(challenge: ProofConfirmFake.Export(fake.ChallengePath, fake.SolutionBytes)));

        AssertRefused(fake, digest, ProofResultWords.PACKAGE_HASH_MISMATCH);
        AssertRefused(fake, size, ProofResultWords.PACKAGE_HASH_MISMATCH);
    }

    [Test]
    public void AChallengesExportOfAnotherPolicyIsRefusedTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var narrow = ProofConfirmPolicy.Of(["propext", "Quot.sound"], false);

        var result = Run(fake, fake.Request(exportKey: narrow.ChallengeExportKey(ProofConfirmFake.CHALLENGE_KEY)));
        var otherChallenge = Run(fake, fake.Request(exportKey: ProofConfirmPolicy.STANDARD.ChallengeExportKey(new string('c', 64))));

        AssertRefused(fake, result, ProofResultWords.PACKAGE_MISMATCH);
        AssertRefused(fake, otherChallenge, ProofResultWords.PACKAGE_MISMATCH);
    }

    [Test]
    public void AMissingExportIsUnreadableTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var gone = new ProofConfirmExport { Path = Path.Combine(fake.Folder, "gone.ndjson"), Sha256 = new string('0', 64), Bytes = 10 };

        AssertRefused(fake, Run(fake, fake.Request(solution: gone)), ProofResultWords.PACKAGE_UNREADABLE);
        AssertRefused(fake, Run(fake, fake.Request(challenge: gone)), ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public void ACancelBeforeTheRunStartsNothingTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        var result = ProofConfirmRun.Run(fake.Setup, fake.Request(), ProofDegreeFake.Roomy(), cancel.Token);

        Assert.Multiple(() =>
        {
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.CANCELLED));
            Assert.That(result.Result, Is.Empty);
            Assert.That(fake.Ran, Is.False);
        });
    }

    [Test]
    public void AMachineThatCanNeverHoldTheComparatorRefusesItTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var small = new ProofDegreeFake(ProofDegreeFake.Linux(cores: 4, total: 2, available: 1.9)).Admission();

        var result = ProofConfirmRun.Run(fake.Setup, fake.Request(), small);

        AssertRefused(fake, result, ProofResultWords.MEMORY_INSUFFICIENT);
        Assert.That(result.Message, Does.StartWith("the machine cannot hold the comparator"));
    }

    [Test]
    public void AMachineTooSmallForTheProfileConfirmsTest()
    {
        using var fake = new ProofConfirmFake();
        fake.Orders("accepted");
        var small = new ProofDegreeFake(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4)).Admission();

        var result = ProofConfirmRun.Run(fake.Setup, fake.Request(), small);

        Assert.That((result.Refusal, result.Result), Is.EqualTo(("", ProofRunWords.CONFIRMED)), "a confirmation holds two exports and no profile");
        Assert.That(small.Held, Is.Zero);
    }

    [TestCase(44_000_000L, 2_000_000L, 1.1, 2.0)]
    [TestCase(255_000_000L, 255_000_000L, 1.25, 2.0)]
    [TestCase(1L << 30, 1L << 30, 5.26, 5.2)]
    public void TheShareAndTheCapGrowWithTheExportsTest(long solution, long challenge, double share, double cap)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofConfirmRequest.ShareOf(solution + challenge) / (double)(1L << 30), Is.EqualTo(share).Within(0.2));
            Assert.That(ProofConfirmRequest.CapOf(solution + challenge) / (double)(1L << 30), Is.GreaterThanOrEqualTo(cap));
        });
    }

    #endregion

    #region Tools

    private static ProofConfirmResult Run(ProofConfirmFake fake, ProofConfirmRequest request)
    {
        return ProofConfirmRun.Run(fake.Setup, request, ProofDegreeFake.Roomy());
    }

    private static void AssertRefused(ProofConfirmFake fake, ProofConfirmResult result, string code)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Refusal, Is.EqualTo(code));
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.NONE), "the comparator did not run");
            Assert.That(result.Outcome, Is.EqualTo(ProofResultWords.UNDETERMINED), "a refusal of the input is no verdict");
            Assert.That(result.Result, Is.Empty);
            Assert.That(fake.Ran, Is.False);
        });
    }

    #endregion
}
