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
/// cannot hold the cap refuses the package before it fetches anything, and says why in numbers; on Windows,
/// where the tree's commit at this size was not measured before, nanoda then runs once more in its Job
/// Object under the cap without the floor, when the machine's commit holds the cap, to measure it. Run by
/// hand: one verification a job (<c>PROOF_REPLAY_LARGE</c>: <c>compare</c> or <c>kernel</c>).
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
    public async Task TheLargeFormalizationIsAcceptedUnderTheCapsOfTheRuleTest()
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

        var result = await node.RunAsync($"kit={NAME} copy=honest", package);

        if (result.FaultCode == ProofResultWords.MEMORY_INSUFFICIENT)
        {
            var reason = string.Join(" | ", node.Log.Lines.Select(line => line.Text).Where(text => text.Contains("GiB", StringComparison.Ordinal)));
            ProofReplayRealNode.Keep("measures.txt", $"REFUSED {Figures("refused", ProofDegreeMachine.Current())} reason=\"{reason}\"\n");
            if (OperatingSystem.IsWindows() && verification == ProofResultWords.KERNEL)
                await WithoutTheFloorAsync(node, setup, package, solution);

            Assert.Inconclusive($"this machine cannot hold the cap of {package.Caps.MemoryBytes} bytes now: {reason}");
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

    private static string Figures(string when, ProofDegreeMachine machine)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"MACHINE {when} platform={ProofProfilePlatforms.Current} total={machine.TotalMemory} available={machine.AvailableMemory} commit_limit={machine.CommitLimit} "
            + $"commit_charge={machine.CommitCharge} page_file_growth={machine.PageFileGrowth} cores={machine.Cores}");
    }

    #endregion
}
