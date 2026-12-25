using System.Text.Json;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// A copy of either verification on a node without Lean, the programs' stand-in told what to print: the
/// comparator and nanoda are started as a node starts them, with their configurations; their endings
/// become the copy's result as the table says, with every member the documents ask for and null where
/// they say it is; an input refused before any program, a blob that is not the package's and a machine
/// that cannot hold the cap end the copy before anything runs (the last before anything is fetched); a
/// cap of ours ends the tree and is no ending of the program's; and nothing in a result names the machine.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofVerificationTaskTests
{
    #region Constants

    private static readonly string[] ACCEPTS = [ProofConfirmEndings.KERNEL_RUNNING, ProofConfirmEndings.KERNEL_ACCEPTS, ProofConfirmEndings.OKAY];
    private const string REJECTS = "thread 'thread_1' panicked at src/tc.rs:955:62:\nassertion failed: self.def_eq(u, v)\nthread 'main' panicked at src/tc.rs:173:25:\nA thread in `check_all_declars` panicked while being joined: Any { .. }\n";

    #endregion

    #region Program Tests

    [Test]
    public async Task TheComparatorsAcceptanceIsTheCopysAnswerTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.COMPARE);

        var result = await rig.RunAsync(package, ACCEPTS, ProofConfirmEndings.NO_SANDBOX + "\n");

        var configuration = rig.Written("fake_comparator_config.json")!.RootElement;
        var arguments = rig.Written("fake_comparator_args.json")!.RootElement.EnumerateArray().Select(argument => argument.GetString()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.Empty, result.FaultMessage);
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)));
            Assert.That(result.Verification, Is.EqualTo(ProofResultWords.COMPARE));
            Assert.That(result.Ticket, Is.EqualTo(package.Ticket));
            Assert.That(result.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(result.Precheck.Theorems, Is.EqualTo(3));
            Assert.That(result.ExportSha256, Is.EqualTo(package.ExportSha256));
            Assert.That(result.ChallengeExportSha256, Is.EqualTo(package.ChallengeExportSha256));
            Assert.That(result.Refusal, Is.Empty);
            Assert.That(result.Ending, Is.EqualTo(new ProofEndingData { ExitCode = 0, Signal = null, Message = ProofConfirmEndings.OKAY }).Using<ProofEndingData>((a, b) => a.Is(b)));
            Assert.That(result.Seconds, Is.Positive);
            Assert.That(result.PeakBytes, Is.Null.Or.Positive);
            Assert.That(result.Caps!.Is(package.Caps), Is.True);
            Assert.That(result.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(result.Theorems, Is.Empty, "the comparator writes no axioms: none are made up");
            Assert.That(configuration.GetProperty("theorem_names").EnumerateArray().Select(name => name.GetString()), Is.EqualTo(package.Theorems));
            Assert.That(configuration.GetProperty("permitted_axioms").EnumerateArray().Select(name => name.GetString()), Is.EqualTo(new[] { "propext", "Quot.sound", "Classical.choice" }));
            Assert.That(configuration.GetProperty("enable_nanoda").GetBoolean(), Is.False);
            Assert.That(arguments, Does.Contain("--inadvisably-no-sandbox"));
            Assert.That(arguments[arguments.IndexOf("--challenge-from-export") + 1], Is.EqualTo(Path.Combine(rig.Job, ProofReplayInputs.CHALLENGE)));
            Assert.That(arguments[arguments.IndexOf("--solution-from-export") + 1], Is.EqualTo(Path.Combine(rig.Job, ProofReplayInputs.SOLUTION)));
        });
        AssertNoMachine(rig, result);
    }

    [TestCase(ProofResultWords.COMPARE)]
    [TestCase(ProofResultWords.KERNEL)]
    public async Task EveryBlobACopyAsksForIsNamedByItsPackageTest(string verification)
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(verification);
        var before = rig.Blobs.Ids;

        var result = await rig.RunAsync(package, ACCEPTS, ProofConfirmEndings.NO_SANDBOX + "\n");

        Assert.Multiple(() =>
        {
            Assert.That(rig.Blobs.Asked, Does.Contain(package.ExportBlobId));
            Assert.That(rig.Blobs.Asked, Is.SubsetOf(ProofTestBlobWalk.Find(package)));
            Assert.That(rig.Blobs.Ids, Is.EquivalentTo(before), "a verification makes no blob");
            Assert.That(ProofTestBlobWalk.Find(result), Is.Empty);
        });
    }

    [Test]
    public async Task NanodasRejectionIsTheCopysAnswerAndItsConfigurationIsTheComparatorsTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);

        var result = await rig.RunAsync(package, stderr: REJECTS, exit: 101);

        var arguments = rig.Written("fake_comparator_args.json")!.RootElement.EnumerateArray().Select(argument => argument.GetString()).ToList();
        using var configuration = JsonDocument.Parse(File.ReadAllText(Path.Combine(rig.Job, ProofKernelRun.CONFIG)));
        var root = configuration.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED)));
            Assert.That(result.Ending!.ExitCode, Is.EqualTo(101));
            Assert.That(result.Ending.Message, Is.EqualTo("tc.rs:955: assertion failed: self.def_eq(u, v)"));
            Assert.That(result.ChallengeExportSha256, Is.Null, "nanoda reads no challenge");
            Assert.That(rig.Blobs.Downloads, Is.EqualTo(1), "nor is it fetched");
            Assert.That(arguments, Is.EqualTo(new[] { Path.Combine(rig.Job, ProofKernelRun.CONFIG) }));
            Assert.That(root.GetProperty("use_stdin").GetBoolean(), Is.False);
            Assert.That(root.GetProperty("export_file_path").GetString(), Is.EqualTo(Path.Combine(rig.Job, ProofReplayInputs.SOLUTION)));
            Assert.That(root.GetProperty("permitted_axioms").EnumerateArray().Select(name => name.GetString()), Is.EqualTo(new[] { "propext", "Quot.sound", "Classical.choice" }));
            Assert.That(root.GetProperty("unpermitted_axiom_hard_error").GetBoolean(), Is.False);
            Assert.That(root.GetProperty("num_threads").GetInt32(), Is.EqualTo(ProofKernelRun.THREADS));
            Assert.That(root.GetProperty("nat_extension").GetBoolean() && root.GetProperty("string_extension").GetBoolean(), Is.True);
        });
    }

    [Test]
    public async Task ThePolicyIsTheEffectiveOneTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);
        package.PermittedAxioms = ["sorryAx", "Classical.choice", "Mine.axiom", "Lean.ofReduceBool", "propext"];
        package.AllowNative = true;

        await rig.RunAsync(package);

        using var configuration = JsonDocument.Parse(File.ReadAllText(Path.Combine(rig.Job, ProofKernelRun.CONFIG)));
        Assert.That(configuration.RootElement.GetProperty("permitted_axioms").EnumerateArray().Select(name => name.GetString()),
            Is.EqualTo(new[] { "propext", "Classical.choice", "Mine.axiom" }), "sorryAx never, a native axiom never by its name");
    }

    [Test]
    public async Task AnEndingTheComparatorDoesNotKnowIsACrashTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.COMPARE);

        var result = await rig.RunAsync(package, stderr: ProofConfirmEndings.NO_SANDBOX + "\nerror: something nobody pinned\n", exit: 1);

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED)));
            Assert.That(result.Ending!.ExitCode, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task TheWallCapEndsTheTreeAndIsNoEndingOfTheProgramsTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);
        package.Caps = new ProofCapsData { MemoryBytes = package.Caps.MemoryBytes, WallSeconds = 2 };

        var result = await rig.RunAsync(package, sleep: 60);

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.TIMEOUT, ProofResultWords.UNDETERMINED)));
            Assert.That(result.Ending, Is.Null);
            Assert.That(result.Seconds, Is.InRange(2, 40));
            Assert.That(result.Caps!.WallSeconds, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task ACancelEndsTheCopyWithNothingTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);
        using var cancel = new CancellationTokenSource();
        cancel.CancelAfter(TimeSpan.FromSeconds(3));

        Assert.That(async () => await rig.RunAsync(package, sleep: 60, token: cancel.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    #endregion

    #region Refusal Tests

    [Test]
    public async Task APrecheckRefusalEndsTheCopyBeforeAnyProgramTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.COMPARE);
        package.Theorems = [.. package.Theorems, "not_declared"];

        var result = await rig.RunAsync(package, ACCEPTS);

        Assert.Multiple(() =>
        {
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED)));
            Assert.That(result.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.THEOREM_MISSING));
            Assert.That(result.Refusal, Is.Empty);
            Assert.That(result.Ending, Is.Null);
            Assert.That(result.Seconds, Is.Null);
            Assert.That(result.PeakBytes, Is.Null);
            Assert.That(result.Caps, Is.Null);
            Assert.That(result.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(rig.Written("fake_comparator_args.json"), Is.Null, "no program started");
        });
    }

    [Test]
    public async Task AnExportOfAnotherDigestEndsTheCopyBeforeAnyProgramTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);
        var honest = package.ExportSha256;
        package.ExportSha256 = new string('c', 64);

        var result = await rig.RunAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(result.Refusal, Is.EqualTo(ProofRunRefusals.EXPORT_DIGEST_MISMATCH));
            Assert.That(result.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(result.ExportSha256, Is.EqualTo(honest), "the digest the copy read");
            Assert.That(result.Ending, Is.Null);
            Assert.That(rig.Written("fake_comparator_args.json"), Is.Null);
        });
    }

    [Test]
    public async Task ABlobOfAnotherDigestIsNotWorkedOnTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.COMPARE);
        package.ExportBlobSha256 = new string('d', 64);

        var result = await rig.RunAsync(package, ACCEPTS);

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.UNAVAILABLE));
            Assert.That(result.Precheck, Is.Null);
            Assert.That(result.Ending, Is.Null);
            Assert.That(rig.Written("fake_comparator_args.json"), Is.Null);
        });
    }

    [Test]
    public async Task AMachineThatCannotHoldTheCapRefusesBeforeItFetchesAnythingTest()
    {
        using var rig = new ProofReplayRig(ProofDegreeFake.Linux(cores: 2, total: 4, available: 3));
        var package = await rig.PackageAsync(ProofResultWords.COMPARE);
        package.Caps = new ProofCapsData { MemoryBytes = 8L << 30, WallSeconds = 600 };

        var result = await rig.RunAsync(package, ACCEPTS);

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(rig.Blobs.Downloads, Is.Zero);
            Assert.That(rig.Server.Requests, Is.Empty, "nor is the toolchain fetched");
        });
    }

    [Test]
    public async Task AWindowsMachineWithoutItsFloorOfCommitRefusesBeforeItFetchesAnythingTest()
    {
        using var rig = new ProofReplayRig(ProofDegreeFake.Windows(cores: 4, total: 16, available: 13, limit: 24, charge: 6));
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);
        package.Caps = new ProofCapsData { MemoryBytes = ProofDegreeFake.Bytes(11.9), WallSeconds = 600 };

        var result = await rig.RunAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(rig.Blobs.Downloads, Is.Zero);
            Assert.That(rig.Log.Text, Does.Contain("the machine keeps free"));
        });
    }

    [Test]
    public async Task APackageOfAnotherVersionIsNotWorkedOnTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.KERNEL);
        package.RequiredControllerVersion = "0.0.1";

        var result = await rig.RunAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.VERSION_MISMATCH));
            Assert.That(rig.Blobs.Downloads, Is.Zero);
        });
    }

    #endregion

    #region Progress Tests

    [Test]
    public async Task TheUserSeesTheBytesThenTheProgramsPhaseTest()
    {
        using var rig = new ProofReplayRig();
        var package = await rig.PackageAsync(ProofResultWords.COMPARE);

        await rig.RunAsync(package, ACCEPTS, sleep: 1);

        var words = rig.Reports.Select(report => report.Words).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(words, Has.Some.StartsWith("fetching the export"));
            Assert.That(words, Has.Some.StartsWith("checking the export's structure"));
            Assert.That(words, Has.Some.StartsWith("the comparator judges the export"));
            Assert.That(words[^1], Is.EqualTo("done"));
            Assert.That(rig.Reports.Select(report => report.Fraction), Is.All.InRange(0.0, 1.0));
        });
    }

    #endregion

    #region Tools

    private static void AssertNoMachine(ProofReplayRig rig, ProofVerificationResultData result)
    {
        ProofNodeLeaks.AssertNone(rig.Job, [result.ToString(), result.Ending?.Message, result.FaultMessage, JsonSerializer.Serialize(result)]);
    }

    #endregion
}
