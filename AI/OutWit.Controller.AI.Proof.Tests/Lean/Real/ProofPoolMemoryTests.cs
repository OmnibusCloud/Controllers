using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// What pooled processes of the profile hold of a machine, measured on the build server before any
/// other Lean work there: the machine's figures and its page files before; then for one, two and
/// three pooled processes after the import, and for one and two after a few golden items each,
/// the commit charged, the memory in use, each process's own and shared memory (on Windows its
/// private working set, its working set, its commit; on Linux its anonymous and file-backed
/// resident memory) and the page files' size; whether the third process could start and import;
/// the machine's figures when all have ended; and what the degree's rule answers on the machine.
/// It measures and prints; it holds the machine to nothing but having imported one.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.MEMORY)]
[Order(1)]
[NonParallelizable]
public sealed class ProofPoolMemoryTests
{
    #region Constants

    private const int PROCESSES = 3;
    private const int ITEMS_EACH = 8;
    private static readonly TimeSpan IMPORT_CAP = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SETTLE = TimeSpan.FromSeconds(3);

    #endregion

    #region Measure Tests

    [Test]
    public void TheMemoryOfOneTwoAndThreePooledProcessesIsMeasuredTest()
    {
        var setup = ProofLeanData.RequireRepl(ProofLeanData.WithPrelude(ProofLeanData.RequireProfile(), out var build));
        Assert.That(build.Built, Is.True, build.Said);
        var folder = Path.Combine(ProofLeanData.Work(), "memory");
        var items = ProofLeanGolden.Items(Path.Combine(folder, "items")).Where(item => item.Item != null && item.Expected == ProofCheckWords.ACCEPTED).Take(PROCESSES * ITEMS_EACH).ToList();
        var header = ProofPoolReplProtocol.Header(items[0].Item!);
        var admission = ProofDegreeFake.Roomy();
        var report = new StringBuilder();

        PageFiles(report);
        Figures(report, "before", []);
        var processes = new List<ProofPoolRepl>();
        try
        {
            for (var count = 1; count <= PROCESSES; count++)
            {
                var repl = ProofPoolRepl.Start(setup, Path.Combine(folder, "process-" + count), 0, admission);
                var import = repl.Import(header, IMPORT_CAP, CancellationToken.None);
                report.Append(CultureInfo.InvariantCulture, $"process {count}: import {import.Ending} in {import.Seconds:F1} s").AppendLine();
                if (import.Ending != ProofPoolEnding.Answered)
                {
                    report.Append("  it said: ").Append(import.Said.ReplaceLineEndings(" ")).AppendLine();
                    repl.Dispose();
                    Figures(report, $"process {count} could not import", processes);
                    break;
                }

                processes.Add(repl);
                Thread.Sleep(SETTLE);
                Figures(report, $"{count} pooled after the import", processes);
                if (count == PROCESSES)
                    continue;

                foreach (var item in items.Skip((count - 1) * ITEMS_EACH).Take(ITEMS_EACH))
                    repl.Ask(item.Item!, null, CancellationToken.None);

                Thread.Sleep(SETTLE);
                Figures(report, $"{count} pooled, the last after {ITEMS_EACH} items", processes);
            }
        }
        finally
        {
            processes.ForEach(process => process.Dispose());
        }

        Thread.Sleep(TimeSpan.FromSeconds(10));
        Figures(report, "all ended, 10 s later", []);
        var machine = ProofDegreeMachine.Current();
        report.Append("the degree's rule on this machine now: ").Append(ProofDegree.Of(machine).Reason).AppendLine();
        TestContext.Out.Write(report.ToString());
        ProofLeanGolden.Remove(folder);

        Assert.That(processes, Is.Not.Empty, "one pooled process imported the profile");
    }

    #endregion

    #region Tools

    private static void PageFiles(StringBuilder report)
    {
        if (!OperatingSystem.IsWindows())
            return;

        foreach (var file in ProofDegreePageFiles.Read())
        {
            report.Append(CultureInfo.InvariantCulture, $"page file: {Gib(file.Current)} GiB now ({Gib(file.InUse)} in use, peak {Gib(file.Peak)}), "
                + $"stated bounds {Gib(file.Minimum)}-{Gib(file.Maximum)} GiB, its volume {Gib(file.VolumeFree)} of {Gib(file.VolumeSize)} GiB free").AppendLine();
        }

        var setting = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "PagingFiles", null);
        report.Append("page files as set: ").Append(setting is string[] lines ? string.Join(" | ", lines) : "unknown").AppendLine();
    }

    private static void Figures(StringBuilder report, string when, List<ProofPoolRepl> processes)
    {
        var machine = ProofDegreeMachine.Current();
        var pageFiles = OperatingSystem.IsWindows() ? ProofDegreePageFiles.Read().Sum(file => file.Current) : 0;
        report.Append(CultureInfo.InvariantCulture, $"{when}: memory in use {Gib(machine.TotalMemory - machine.AvailableMemory)} of {Gib(machine.TotalMemory)} GiB "
            + $"({Gib(machine.AvailableMemory)} available)");
        if (OperatingSystem.IsWindows())
            report.Append(CultureInfo.InvariantCulture, $"; commit {Gib(machine.CommitCharge)} of {Gib(machine.CommitLimit)} GiB; page files {Gib(pageFiles)} GiB, may grow by {Gib(machine.PageFileGrowth)}");

        report.AppendLine();
        foreach (var process in processes)
            report.Append("  ").Append(Own(process.Id)).AppendLine();
    }

    private static string Own(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            if (OperatingSystem.IsWindows())
            {
                var counters = new ProofDegreeNative.PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)Marshal.SizeOf<ProofDegreeNative.PROCESS_MEMORY_COUNTERS_EX2>() };
                if (!ProofDegreeNative.K32GetProcessMemoryInfo(process.Handle, ref counters, counters.cb))
                    return "a process: its figures could not be read";

                // A system older than Windows 11 leaves the private working set and the shared commit at 0: then they are not stated.
                var workingSet = (long)counters.WorkingSetSize;
                var own = (long)counters.PrivateWorkingSetSize;
                var split = own > 0
                    ? string.Create(CultureInfo.InvariantCulture, $", of it its own {Mib(own)} and shared {Mib(workingSet - own)}")
                    : " (the system states no private part of it)";
                var shared = counters.SharedCommitUsage > 0 ? string.Create(CultureInfo.InvariantCulture, $", shared commit {Mib((long)counters.SharedCommitUsage)} MiB") : "";
                return string.Create(CultureInfo.InvariantCulture, $"a process: working set {Mib(workingSet)} MiB{split}; commit {Mib((long)counters.PrivateUsage)} MiB{shared}");
            }

            var status = File.ReadAllLines($"/proc/{id}/status").Where(line => line.StartsWith("Vm", StringComparison.Ordinal) || line.StartsWith("Rss", StringComparison.Ordinal))
                .Where(line => line.StartsWith("VmRSS", StringComparison.Ordinal) || line.StartsWith("Rss", StringComparison.Ordinal))
                .Select(line => string.Join(' ', line.Split(' ', '\t').Where(part => part.Length > 0)));
            return "a process: " + string.Join(", ", status);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return "a process: its figures could not be read (" + exception.GetType().Name + ")";
        }
    }

    private static string Gib(long bytes)
    {
        return (bytes / (double)(1L << 30)).ToString("F1", CultureInfo.InvariantCulture);
    }

    private static long Mib(long bytes)
    {
        return bytes >> 20;
    }

    #endregion
}
