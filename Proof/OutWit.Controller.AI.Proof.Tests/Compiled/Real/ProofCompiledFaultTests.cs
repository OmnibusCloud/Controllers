using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// What goes wrong on a node with a project's compiled files, on the check profile's revision (PFR): a compiled file
/// cut short, which the manifest names as it is (its submitter sent it so), is never a rejection, for the export and
/// for the module's replay: cut in its header it is <c>load_error</c> (Lean says the header is invalid); cut in its data
/// it crashes Lean's own programs, which map the file and read past its end without a word (a signal, an exception
/// code), and is <c>crashed</c>. A copy whose caps are too small for its programs ends <c>memory_cap</c> or
/// <c>timeout</c>, and leaves no program of the store running.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.FAULTS)]
[NonParallelizable]
public sealed class ProofCompiledFaultTests
{
    #region Constants

    private const string PROJECT = "pfr";

    /// <summary>The memory cap of the capped copy: below the own memory of either program, on every means of the tree.</summary>
    private const long MEMORY_CAP = 32L << 20;

    #endregion

    #region Fault Tests

    [TestCase("header", 40, ProofResultWords.COMPLETED, ProofCompiledEndings.LOAD_ERROR)]
    [TestCase("data", -1, ProofResultWords.CRASHED, "")]
    public async Task ACompiledFileCutShortIsNeverARejectionTest(string where, long keep, string execution, string refusal)
    {
        using var rig = ProofCompiledRig.Require();
        var honest = rig.Kit(PROJECT);
        var sandbox = rig.Sandbox();
        var kit = Cut(rig, honest, honest.SolutionModule, keep, where);
        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, null));
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, null, [honest.SolutionModule]));
        var row = rig.Rows(replay).Single();
        rig.Record($"cut-{where}", new
        {
            export = new { export.FaultCode, export.Execution, export.Refusal, export.Message, export.CheckOutcome },
            replay = new { replay.FaultCode, replay.Execution, replay.Outcome, replay.Refusal, row.ExitCode, row.Signal, row.Message },
            sandbox = new { export = export.Sandbox, replay = replay.Sandbox }
        });

        Assert.Multiple(() =>
        {
            Assert.That((export.FaultCode, export.Execution, export.Refusal), Is.EqualTo(("", execution, refusal)), export.Message);
            Assert.That(export.CheckOutcome, Is.Null, "no check runs without an export");
            Assert.That((replay.FaultCode, row.Execution, row.Outcome, row.Refusal), Is.EqualTo(("", execution, ProofResultWords.UNDETERMINED, refusal)), row.Message);
            Assert.That(replay.Outcome, Is.Not.EqualTo(ProofResultWords.KERNEL_REJECTED));
            Assert.That((export.Sandbox, replay.Sandbox), Is.EqualTo((sandbox, sandbox)), "the programs ran in the sandbox the probe found");
        });
    }

    [TestCase("memory")]
    [TestCase("wall")]
    public async Task ACappedCopyEndsByItsCapAndLeavesNothingRunningTest(string cap)
    {
        using var rig = ProofCompiledRig.Require();
        var kit = rig.Kit(PROJECT);
        var sandbox = rig.Sandbox();
        // A cap below what the programs hold of their own: under a scope the cap holds the tree's own memory (the scope's
        // anonymous memory), not the files Lean maps, and leanchecker holds about 0.1 GiB of its own beside them.
        var caps = cap == "memory" ? new ProofCapsData { MemoryBytes = MEMORY_CAP } : new ProofCapsData { WallSeconds = 3 };
        var watch = Stopwatch.StartNew();
        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, null, caps: caps));
        var exportSeconds = watch.Elapsed.TotalSeconds;
        var running = Running(rig);
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, null, caps: caps));
        var after = Running(rig);
        var word = cap == "memory" ? ProofResultWords.MEMORY_CAP : ProofResultWords.TIMEOUT;
        rig.Record($"capped-{cap}", new
        {
            export = new { export.FaultCode, export.Execution, export.Refusal, export.Message, seconds = exportSeconds },
            replay = new { replay.FaultCode, replay.Execution, replay.Outcome, replay.Modules, replay.NotCompleted, replay.Seconds, replay.PeakBytes },
            running_after_export = running, running_after_replay = after, sandbox = new { export = export.Sandbox, replay = replay.Sandbox }
        });

        Assert.Multiple(() =>
        {
            Assert.That((export.FaultCode, export.Execution), Is.EqualTo(("", word)), export.Message);
            Assert.That((replay.FaultCode, replay.Execution, replay.Outcome), Is.EqualTo(("", word, ProofResultWords.UNDETERMINED)));
            Assert.That(running, Is.Empty, "no program of the store runs after a capped export");
            Assert.That(after, Is.Empty, "no program of the store runs after a capped replay");
            Assert.That((export.Sandbox, replay.Sandbox), Is.EqualTo((sandbox, sandbox)), "the programs ran in the sandbox the probe found");
        });
    }

    #endregion

    #region Tools

    /// <summary>A copy of a project whose module's compiled file is cut short, its manifest naming the file as it is now.</summary>
    private static ProofCompiledKit Cut(ProofCompiledRig rig, ProofCompiledKit honest, string module, long keep, string label)
    {
        var folder = Path.Combine(rig.Work, "cut-" + label);
        var name = module.Replace('.', '/') + ".olean";
        Directory.CreateDirectory(Path.Combine(folder, ProofCompiledKit.HONEST));
        foreach (var file in new[] { "facts.json", "challenge.ndjson.zst" })
            File.Copy(Path.Combine(Path.GetDirectoryName(honest.Folder)!, file), Path.Combine(folder, file), overwrite: true);

        var zip = Path.Combine(folder, ProofCompiledKit.HONEST, "compiled.zip");
        byte[] cut;
        using (var source = ZipFile.OpenRead(Path.Combine(honest.Folder, "compiled.zip")))
        using (var target = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            cut = [];
            foreach (var entry in source.Entries)
            {
                using var input = entry.Open();
                using var bytes = new MemoryStream();
                input.CopyTo(bytes);
                var content = bytes.ToArray();
                if (entry.FullName == name)
                    content = cut = content[..(int)(keep > 0 ? keep : content.Length / 2)];

                using var output = target.CreateEntry(entry.FullName).Open();
                output.Write(content);
            }
        }

        var manifest = File.ReadAllText(Path.Combine(honest.Folder, "manifest.json"));
        var original = honest.Modules.Single(entry => entry.Module == module).Olean!;
        manifest = manifest.Replace(original, Convert.ToHexStringLower(SHA256.HashData(cut)), StringComparison.Ordinal)
            .Replace(honest.ArchiveSha256, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(zip))), StringComparison.Ordinal)
            .Replace("\"blob_bytes\": " + honest.ArchiveBytes, "\"blob_bytes\": " + new FileInfo(zip).Length, StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(folder, ProofCompiledKit.HONEST, "manifest.json"), manifest);
        return ProofCompiledKit.Of(rig.Work, "cut-" + label);
    }

    /// <summary>The programs that run now from the node's store: none may outlive its copy.</summary>
    private static List<string> Running(ProofCompiledRig rig)
    {
        var store = Path.GetFullPath(rig.Node.Store.Folder);
        var running = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is { } file && Path.GetFullPath(file).StartsWith(store, StringComparison.OrdinalIgnoreCase))
                        running.Add(process.ProcessName);
                }
                catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // a process of the system's, or one that ended while it was asked
                }
            }
        }

        return running;
    }

    #endregion
}
