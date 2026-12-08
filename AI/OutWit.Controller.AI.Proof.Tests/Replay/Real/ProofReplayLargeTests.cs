using System.Globalization;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;
using ZstdSharp;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// The shorter RH/GRH formalization, as its verification report publishes its compact export and its
/// challenge's export, through one verification of the full stage on a node of the build server under the
/// caps the rule gives: the seconds and the whole tree's peak against the caps are recorded. A machine that
/// cannot hold the cap now refuses the package before it fetches anything, with <c>memory_insufficient</c> and
/// the figures in its log, and that ending is held as exactly as an acceptance: <c>compare</c> at this size is
/// capped at 13.54 GiB, which the memory a 16 GB runner has available (13.5-13.6 GiB) holds on one runner and
/// misses on another by a few mebibytes, so the job holds whichever of the two the machine's memory decides,
/// and the records say which. On Windows,
/// where the tree's commit at this size was not measured before, nanoda then runs once more in its Job
/// Object under the cap without the floor, when the machine's commit holds the cap, to measure it. Before it,
/// the structural pre-check of the packed export runs alone in a process of its own, as a node runs it, and
/// its seconds, its peak and what it counted are recorded. Run by hand: one verification a job
/// (<c>PROOF_REPLAY_LARGE</c>: <c>compare</c> or <c>kernel</c>).
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofReplayRealNode.CATEGORY)]
[Category(ProofReplayRealNode.LARGE)]
[NonParallelizable]
public sealed class ProofReplayLargeTests
{
    #region Constants

    /// <summary>The verification a job runs: <c>compare</c> or <c>kernel</c>.</summary>
    public const string VERIFICATION_VARIABLE = "PROOF_REPLAY_LARGE";

    private const string NAME = "grh";

    #endregion

    #region Large Tests

    [Test]
    public async Task TheLargeFormalizationIsAcceptedUnderTheCapsOrRefusedBeforeAnythingWhereTheyAreNotFreeTest()
    {
        var node = ProofReplayRealNode.Require();
        var verification = Environment.GetEnvironmentVariable(VERIFICATION_VARIABLE) ?? "";
        Assert.That(verification, Is.AnyOf(ProofResultWords.COMPARE, ProofResultWords.KERNEL), $"{VERIFICATION_VARIABLE} names the verification of this job");
        var setup = await node.SetupAsync();
        var solution = node.Kit(NAME, "solution");
        var challenge = node.Kit(NAME, "challenge");
        var package = await node.PackageAsync(verification, solution, challenge, ProofReplayPins.GRH);
        var machine = ProofDegreeMachine.Current();
        ProofReplayRealNode.Keep("measures.txt", Figures("before", machine) + "\n");
        Precheck(node, package, solution);

        var result = await node.RunAsync($"kit={NAME} copy=honest", package);
        foreach (var line in node.Log.Lines.Select(line => line.Text).Where(text => text.Contains("pre-check of", StringComparison.Ordinal) || text.Contains("written and held", StringComparison.Ordinal)))
            ProofReplayRealNode.Keep("measures.txt", $"NODE platform={ProofProfilePlatforms.Current} {line}\n");

        if (result.FaultCode == ProofResultWords.MEMORY_INSUFFICIENT)
        {
            var reason = string.Join(" | ", node.Log.Lines.Select(line => line.Text).Where(text => text.Contains("GiB", StringComparison.Ordinal)));
            ProofReplayRealNode.Keep("measures.txt", $"REFUSED {Figures("refused", ProofDegreeMachine.Current())} reason=\"{reason}\"\n");
            if (OperatingSystem.IsWindows() && verification == ProofResultWords.KERNEL)
                await WithoutTheFloorAsync(node, setup, package, solution);

            Assert.Multiple(() =>
            {
                Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.UNAVAILABLE, ProofResultWords.UNDETERMINED)));
                Assert.That(result.Precheck, Is.Null, "refused before the export was fetched or read");
                Assert.That(result.Ending, Is.Null);
                Assert.That(reason, Does.Contain("this machine cannot run it now: ").Or.Contain("they do not hold the cap of"));
                Assert.That(reason, Does.Contain($"{Shown(package.Caps.MemoryBytes)} GiB"), "the figures name the cap");
                Assert.That(node.Running(), Is.Empty);
            });
            Assert.Pass($"refused before anything was fetched: this machine cannot hold the cap of {package.Caps.MemoryBytes} bytes now: {reason}");
        }

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.Empty, result.FaultMessage);
            Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)), result.Ending?.Message);
            Assert.That(result.Precheck!.Lines, Is.EqualTo(94_888_225));
            Assert.That(result.PeakBytes, Is.Positive.And.LessThanOrEqualTo(package.Caps.MemoryBytes));
            Assert.That(result.Seconds, Is.LessThan(package.Caps.WallSeconds));
            Assert.That(node.Running(), Is.Empty);
        });
    }

    #endregion

    #region Tools

    /// <summary>
    /// nanoda in its Job Object under the cap, without the floor and without the node: a measurement of the
    /// tree's commit, made only when the machine's commit holds the cap with a gibibyte to spare.
    /// </summary>
    private static async Task WithoutTheFloorAsync(ProofReplayRealNode node, ProofLeanSetup setup, ProofVerificationPackageData package, string solution)
    {
        var machine = ProofDegreeMachine.Current();
        var chargeable = machine.CommitLimit + machine.PageFileGrowth - machine.CommitCharge;
        if (chargeable < package.Caps.MemoryBytes + (1L << 30))
        {
            ProofReplayRealNode.Keep("measures.txt", $"NOT MEASURED without the floor: {chargeable} bytes of commit can be charged, the cap is {package.Caps.MemoryBytes}\n");
            return;
        }

        var folder = Path.Combine(node.Work, "without-floor");
        Directory.CreateDirectory(folder);
        var export = Path.Combine(folder, ProofReplayInputs.SOLUTION);
        await using (var input = new DecompressionStream(File.OpenRead(solution)))
        await using (var output = File.Create(export))
            await input.CopyToAsync(output);

        var config = Path.Combine(folder, ProofKernelRun.CONFIG);
        await File.WriteAllTextAsync(config, ProofKernelRun.Configuration(export, ProofConfirmPolicy.STANDARD));
        var lines = new ProofConfirmOutput();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = ProofKernelRun.Program(setup),
            Arguments = [config],
            Folder = folder,
            Environment = new Dictionary<string, string>(ProofLeanEnvironment.ForComparator(setup, folder)) { ["PATH"] = setup.Bin },
            WallCap = TimeSpan.FromSeconds(package.Caps.WallSeconds),
            MemoryCap = package.Caps.MemoryBytes,
            ErrorTail = ProofKernelRun.ERROR_TAIL
        }, lines);
        var (execution, outcome, message) = ProofKernelEndings.Classify(process, lines.Lines);
        ProofReplayRealNode.Keep("measures.txt", string.Create(CultureInfo.InvariantCulture,
            $"MEASURE kit={NAME} copy=without-floor platform={ProofProfilePlatforms.Current} verification=kernel execution={execution} outcome={outcome} "
            + $"seconds={process.Seconds:F1} peak={process.PeakMemory} cap={package.Caps.MemoryBytes} {Figures("after", ProofDegreeMachine.Current())} message=\"{message}\"\n"));
        OutWit.Controller.AI.Proof.Node.ProofNodeFolders.Remove(folder);
    }

    /// <summary>The pre-check of the packed export alone, in a process of its own: its line, and the tree's sampled peak beside the process's own.</summary>
    private static void Precheck(ProofReplayRealNode node, ProofVerificationPackageData package, string solution)
    {
        var request = Mock.ProofProcessPrograms.TestProgram(
            [ProofTestProgram.PRECHECK, solution, package.ExportBytes.ToString(CultureInfo.InvariantCulture), package.Lean, package.LeanGithash, string.Join(',', package.Theorems)],
            TimeSpan.FromMinutes(30));
        var lines = new ProofConfirmOutput();
        var run = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = request.Program,
            Arguments = request.Arguments,
            Folder = node.Work,
            Environment = new Dictionary<string, string>(request.Environment)
            {
                ["DOTNET_ROOT"] = Path.GetDirectoryName(request.Program) ?? "",
                ["HOME"] = node.Work
            },
            WallCap = request.WallCap,
            SampleEvery = TimeSpan.FromMilliseconds(250)
        }, lines);
        var line = lines.Lines.FirstOrDefault(text => text.StartsWith(ProofPrecheckHost.LINE, StringComparison.Ordinal)) ?? $"{ProofPrecheckHost.LINE} none: {run.Ending} {run.ExitCode} {run.ErrorTail}";
        var kept = string.Create(CultureInfo.InvariantCulture, $"{line} sampled={run.PeakMemory} platform={ProofProfilePlatforms.Current} kit={NAME}");
        TestContext.Out.WriteLine(kept);
        ProofReplayRealNode.Keep("measures.txt", kept + "\n");
    }

    private static string Shown(long bytes)
    {
        return (bytes / (double)ProofReplayCaps.GIBIBYTE).ToString("F1", CultureInfo.InvariantCulture);
    }

    private static string Figures(string when, ProofDegreeMachine machine)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"MACHINE {when} platform={ProofProfilePlatforms.Current} total={machine.TotalMemory} available={machine.AvailableMemory} commit_limit={machine.CommitLimit} "
            + $"commit_charge={machine.CommitCharge} page_file_growth={machine.PageFileGrowth} cores={machine.Cores}");
    }

    #endregion
}
