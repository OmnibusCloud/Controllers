using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The process tree on Windows: the program is in its Job Object before it runs a single instruction,
/// what it starts at once is in the job too, and the commit the program is given stays within the memory
/// cap however it grows towards it (the job's peak counts the request Windows refused too). Windows only.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofProcessTreeWindowsTests
{
    #region Constants

    private static readonly TimeSpan CAP = TimeSpan.FromMinutes(2);


    #endregion

    #region SetUp

    [SetUp]
    public void Setup()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Ignore("A Job Object is Windows'.");
    }

    #endregion

    #region Job Tests

    [Test]
    [SupportedOSPlatform("windows")]
    public void TheProgramIsInItsJobBeforeItRunsTest()
    {
        var seen = new List<(bool InJob, uint Suspended)>();
        ProofProcessStartWindows.Suspended = (process, thread, job) =>
        {
            var inJob = ProofProcessWin32.IsProcessInJob(process, job, out var result) && result;
            var count = SuspendThread(thread);
            ResumeThread(thread);
            seen.Add((inJob, count));
        };

        try
        {
            using var tree = ProofProcessTree.Start(ProofProcessPrograms.Shell("exit 0", "exit 0", CAP));
            WaitFor(tree);
        }
        finally
        {
            ProofProcessStartWindows.Suspended = null;
        }

        Assert.That(seen, Is.EqualTo(new[] { (true, 1u) }), "in its job, its first thread suspended once and never resumed yet");
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public void AChildTheProgramStartsAtOnceIsInsideTheJobTest()
    {
        using var tree = (ProofProcessTreeWindows)ProofProcessTree.Start(ProofProcessPrograms.TestProgram([ProofTestProgram.SPAWN, "30"], CAP));
        using var reader = new StreamReader(tree.Output);
        var child = int.Parse(reader.ReadLine() ?? "0", CultureInfo.InvariantCulture);

        Assert.Multiple(() =>
        {
            Assert.That(tree.Holds(tree.Id), Is.True, "the program");
            Assert.That(tree.Holds(child), Is.True, "the child it started");
        });

        tree.Kill();
        WaitFor(tree);
        Assert.That(Gone(child), Is.True, "the child ends with the tree");
    }

    [Test]
    [SupportedOSPlatform("windows")]
    public void AProcessOutsideTheTreeIsNotInItsJobTest()
    {
        using var tree = ProofProcessTree.Start(ProofProcessPrograms.Shell("ping -n 5 127.0.0.1 > nul", "sleep 4", CAP));

        Assert.That(((ProofProcessTreeWindows)tree).Holds(Environment.ProcessId), Is.False);
        tree.Kill();
    }

    #endregion

    #region Commit Tests

    [TestCase(64, 8)]
    [TestCase(192, 8)]
    [TestCase(192, 1)]
    [SupportedOSPlatform("windows")]
    public void TheCommitGivenStaysWithinTheCapAndThePeakPassesItByTheRefusedRequestAloneTest(int capMebibytes, int stepMebibytes)
    {
        var cap = (long)capMebibytes << 20;
        var step = (long)stepMebibytes << 20;
        var request = ProofProcessPrograms.TestProgram([ProofTestProgram.GROW, "1024", "30", stepMebibytes.ToString(CultureInfo.InvariantCulture)], CAP);
        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = request.Program,
            Arguments = request.Arguments,
            Folder = request.Folder,
            Environment = request.Environment,
            WallCap = request.WallCap,
            MemoryCap = cap
        }, new OutWit.Controller.AI.Proof.Confirm.ProofConfirmOutput());
        var given = result.ErrorTail.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => long.Parse(line.Trim(), CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max();

        // Windows counts the request it refuses into the job's peak: the peak passes the cap by less than one request,
        // while what the program was given stays below the cap.
        TestContext.Out.WriteLine($"cap {cap} bytes, step {step}: {result.Ending}, peak {result.PeakMemory} bytes ({result.PeakMemory - cap:+#;-#;0} against the cap), "
                                  + $"given {given} bytes besides the runtime's own, {result.Seconds:F2} s");
        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.MemoryCapped));
            Assert.That(given, Is.LessThanOrEqualTo(cap), "what the program was given");
            Assert.That(given, Is.GreaterThan(cap / 2), "the program grew towards the cap");
            Assert.That(result.PeakMemory, Is.LessThanOrEqualTo(cap + step), "the job's peak, the refused request in it");
        });
    }

    #endregion

    #region Tools

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint SuspendThread(nint hThread);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(nint hThread);

    private static void WaitFor(ProofProcessTree tree)
    {
        var watch = Stopwatch.StartNew();
        while (!tree.HasExited() && watch.Elapsed < CAP)
            Thread.Sleep(20);
    }

    private static bool Gone(int processId)
    {
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(10))
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                if (process.HasExited)
                    return true;
            }
            catch (ArgumentException)
            {
                return true;
            }

            Thread.Sleep(50);
        }

        return false;
    }

    #endregion
}
