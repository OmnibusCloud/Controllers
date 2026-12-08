using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// What nanoda and the comparator really write on a small export of core Lean the toolchain makes here,
/// and on copies of it made wrong on purpose, run as a node runs them (under the caps, in the sandbox
/// where the machine has one): an acceptance; a proof of another statement; an axiom outside the policy; a
/// deep unfolding that overflows nanoda's stack; a configuration nanoda cannot read; an export it cannot
/// open; and the comparator's rejection by Lean's kernel. What each wrote must be its fixture, line for
/// line, on every platform, once what differs from one run to the next is taken out (the numbers of
/// threads, a panic repeated by several threads): the tables are pinned to those files. The endings as
/// seen are kept, as written and as a fixture holds them, so a fixture is only ever what the program
/// wrote. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofReplayRealNode.CATEGORY)]
[Category(ProofReplayRealNode.DRILLS)]
[NonParallelizable]
public sealed class ProofReplayDrillTests
{
    #region Constants

    private const string MODULE = "WitReplayBase";

    /// <summary>Core Lean alone: two small theorems, a definition by recursion and a theorem that unfolds it, a theorem that rests on the standard axioms.</summary>
    private const string BASE = """
        noncomputable def witRec (n : Nat) : Nat := Nat.rec (motive := fun _ => Nat) 0 (fun _ ih => ih) n
        theorem wit_true : 2 + 2 = 4 := rfl
        theorem wit_other : 3 + 3 = 6 := rfl
        theorem wit_slow : witRec 377 = 0 := rfl
        theorem wit_classical (p : Prop) : Or p (Not p) := Classical.em p

        """;

    private static readonly string[] THEOREMS = ["wit_true", "wit_other", "wit_slow", "wit_classical"];
    private static readonly ProofCapsData CAPS = new() { MemoryBytes = 4L << 30, WallSeconds = 300 };

    /// <summary>The depths of the deep unfolding: a hundred thousand, ten million, a billion.</summary>
    private static readonly string[] DEPTHS = ["100000", "10000000", "1000000000"];

    #endregion

    #region Fields

    private ProofReplayRealNode m_node = null!;
    private ProofLeanSetup m_setup = null!;
    private string m_folder = null!;
    private string m_base = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        m_node = ProofReplayRealNode.Require();
        m_setup = await m_node.SetupAsync();
        m_folder = Path.Combine(m_node.Work, "drills");
        Directory.CreateDirectory(m_folder);
        m_base = Make();
    }

    #endregion

    #region Ending Tests

    [TestCase("kernel-accepted")]
    [TestCase("kernel-type")]
    [TestCase("kernel-axiom")]
    [TestCase("kernel-overflow")]
    [TestCase("kernel-panic")]
    [TestCase("kernel-start")]
    [TestCase("compare-kernel")]
    [TestCase("compare-deep")]
    public void TheProgramEndsTheDrillAsItsFixtureSaysTest(string name)
    {
        var (run, output) = Drill(name);
        var written = ProofCheckMessages.Normalise(ProofReplayFixture.Text(run.Process.ExitCode, run.Process.Signal, output, run.Process.ErrorTail),
            ProofCheckRoots.For(m_setup, m_folder, m_folder), cap: 1 << 16);
        var seen = ProofReplayFixture.Canonical(written);
        ProofReplayRealNode.Keep($"endings/{name}.{ProofProfilePlatforms.Current}.written.txt", written);
        ProofReplayRealNode.Keep($"endings/{name}.{ProofProfilePlatforms.Current}.txt", seen);
        TestContext.Out.WriteLine($"{name}: {run.Process.Ending}, {run.Execution}, {run.Outcome}, {run.Process.Seconds:F2} s, {run.Process.PeakMemory >> 20} MiB, {run.Sandbox}\n{seen}");

        var fixture = ProofReplayFixture.Path(name, ProofProfilePlatforms.Current);
        var expected = ProofReplayFixture.DRILLS.Single(drill => drill.Name == name);
        Assert.Multiple(() =>
        {
            Assert.That(run.Process.Ending, Is.EqualTo(ProofProcessEnding.Exited).Or.EqualTo(ProofProcessEnding.Signaled), run.Process.StartError);
            Assert.That(seen, Is.EqualTo(File.Exists(fixture) ? ProofReplayFixture.Read(fixture).Written : "(no fixture)"));
            Assert.That((run.Execution, run.Outcome), Is.EqualTo((expected.Execution, expected.Outcome)));
            Assert.That(m_node.Running(), Is.Empty, "nothing of the tree runs on");
        });
    }

    #endregion

    #region Deep Tests

    /// <summary>
    /// What Lean's own kernel says of the deep unfolding the comparator reads as a rejection, in its own
    /// words (the comparator runs it silent): on the stack the tree inherits and, on Linux and macOS, on the
    /// largest the system lets a process have; on unfoldings of three depths. Each run's exit, seconds, peak
    /// and last lines are kept in the records. It decides nothing.
    /// </summary>
    [Test]
    public void WhatADeepUnfoldingTripsInLeansKernelTest()
    {
        var checker = Path.Combine(m_setup.Bin, OperatingSystem.IsWindows() ? "leanchecker.exe" : "leanchecker");
        var said = new StringBuilder();
        foreach (var depth in DEPTHS)
        {
            var folder = Path.Combine(m_folder, "deep-" + depth);
            Directory.CreateDirectory(folder);
            var export = Copy(folder, path => ProofReplayDoctor.OtherLiteral(m_base, path, "377", depth));
            var environment = new Dictionary<string, string>(ProofLeanEnvironment.ForComparator(m_setup, folder)) { ["PATH"] = m_setup.Bin };
            foreach (var stack in OperatingSystem.IsWindows() ? new[] { "inherited" } : ["inherited", "largest"])
            {
                var (program, arguments) = stack == "inherited"
                    ? (checker, new[] { "--from-export", export })
                    : ("/bin/sh", ["-c", "ulimit -s \"$(ulimit -H -s)\" && echo \"stack $(ulimit -s)\" && exec \"$0\" \"$@\"", checker, "--from-export", export]);
                var output = new ProofConfirmOutput();
                var run = ProofProcessRunner.Run(new ProofProcessRequest
                {
                    Program = program,
                    Arguments = arguments,
                    Folder = folder,
                    Environment = environment,
                    WallCap = TimeSpan.FromSeconds(180),
                    MemoryCap = CAPS.MemoryBytes
                }, output);
                var tail = string.Join(" | ", output.Lines.TakeLast(4).Concat(run.ErrorTail.Split('\n').Where(line => line.Trim().Length > 0).TakeLast(4)));
                said.Append(System.Globalization.CultureInfo.InvariantCulture, $"DEEP platform={ProofProfilePlatforms.Current} depth={depth} stack={stack} ending={run.Ending} exit={run.ExitCode?.ToString() ?? "-"} signal={run.Signal?.ToString() ?? "-"} seconds={run.Seconds:F1} peak={run.PeakMemory} said=\"{tail}\"\n");
            }
        }

        ProofReplayRealNode.Keep($"deep/{ProofProfilePlatforms.Current}.txt", said.ToString());
        TestContext.Out.WriteLine(said.ToString());
        Assert.Pass(said.ToString());
    }

    #endregion

    #region Tools

    /// <summary>The base: elaborated by the toolchain's Lean and exported by its exporter with what the comparator exports beside the theorems.</summary>
    private string Make()
    {
        File.WriteAllText(Path.Combine(m_folder, MODULE + ".lean"), BASE, new UTF8Encoding(false));
        var built = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = m_setup.Lean,
            Arguments = ["-o", MODULE + ".olean", MODULE + ".lean"],
            Folder = m_folder,
            Environment = ProofLeanEnvironment.ForExport(m_setup, m_folder),
            WallCap = TimeSpan.FromMinutes(5)
        }, new ProofConfirmOutput());
        Assert.That((built.Ending, built.ExitCode), Is.EqualTo((ProofProcessEnding.Exited, (int?)0)), built.ErrorTail);

        var pins = m_node.Pins;
        var names = $"{pins.Of("EXPORT_QUOTIENT")} {string.Join(' ', THEOREMS)} {pins.Of("EXPORT_AXIOMS")} {pins.Of("EXPORT_PRIMITIVES")}".Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var path = Path.Combine(m_folder, "base.ndjson");
        using (var file = new ProofProcessFile(path, 1L << 30))
        {
            var exported = ProofProcessRunner.Run(new ProofProcessRequest
            {
                Program = m_setup.LeanExport,
                Arguments = [MODULE, "--", .. names],
                Folder = m_folder,
                Environment = ProofLeanEnvironment.ForExport(m_setup, m_folder),
                WallCap = TimeSpan.FromMinutes(5)
            }, file);
            Assert.That((exported.Ending, exported.ExitCode), Is.EqualTo((ProofProcessEnding.Exited, (int?)0)), exported.ErrorTail);
        }

        TestContext.Out.WriteLine($"the base export: {new FileInfo(path).Length} bytes");
        return path;
    }

    private (ProofReplayRun Run, IReadOnlyList<string> Output) Drill(string name)
    {
        var folder = Path.Combine(m_folder, name);
        Directory.CreateDirectory(folder);
        var means = m_node.Node.Means();
        var standard = ProofConfirmPolicy.STANDARD;
        switch (name)
        {
            case "kernel-accepted":
                return Kernel(means, folder, m_base, standard);
            case "kernel-type":
                return Kernel(means, folder, Copy(folder, path => ProofReplayDoctor.OtherProof(m_base, path, "wit_other", "wit_true")), standard);
            case "kernel-axiom":
                // One axiom left out: every thread that meets it panics with the same words.
                return Kernel(means, folder, m_base, ProofConfirmPolicy.Of(["propext", "Quot.sound"], allowNative: false));
            case "kernel-overflow":
                return Kernel(means, folder, Deep(folder), standard);
            case "kernel-panic":
                // The wrong member first: where nanoda's reader stops does not depend on the length of the machine's path.
                return Nanoda(means, folder, "{\"use_stdin\":false,\"num_threads\":\"four\",\"export_file_path\":\"" + Escaped(m_base) + "\"}");
            case "kernel-start":
                return Nanoda(means, folder, ProofKernelRun.Configuration(Path.Combine(folder, "missing.ndjson"), standard));
            case "compare-kernel":
                return Compare(means, folder, m_base, Copy(folder, path => ProofReplayDoctor.OtherProof(m_base, path, "wit_other", "wit_true")));
            case "compare-deep":
                var deep = Deep(folder);
                return Compare(means, folder, deep, deep);
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "a drill without its fixture");
        }
    }

    private (ProofReplayRun, IReadOnlyList<string>) Kernel(ProofReplayMeans means, string folder, string export, ProofConfirmPolicy policy)
    {
        var run = ProofKernelRun.Run(means, m_setup, folder, export, policy, CAPS);
        return (run, run.Output);
    }

    private (ProofReplayRun, IReadOnlyList<string>) Compare(ProofReplayMeans means, string folder, string challenge, string solution)
    {
        var run = ProofCompareRun.Run(means, m_setup, folder, challenge, solution, THEOREMS, ProofConfirmPolicy.STANDARD, CAPS, CancellationToken.None);
        return (run, run.Output);
    }

    /// <summary>nanoda on a configuration of the drill's own, read by the table.</summary>
    private (ProofReplayRun, IReadOnlyList<string>) Nanoda(ProofReplayMeans means, string folder, string configuration)
    {
        var config = Path.Combine(folder, ProofKernelRun.CONFIG);
        File.WriteAllText(config, configuration, new UTF8Encoding(false));
        var output = new ProofConfirmOutput();
        var environment = new Dictionary<string, string>(ProofLeanEnvironment.ForComparator(m_setup, folder)) { ["PATH"] = m_setup.Bin };
        var launch = ProofReplayLaunch.Of(means, m_setup, folder, ProofKernelRun.Program(m_setup), [config], environment, CAPS);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, output));
        var (execution, outcome, message) = ProofKernelEndings.Classify(process, output.Lines);
        return (new ProofReplayRun { Process = process, Execution = execution, Outcome = outcome, Message = message, Sandbox = launch.Sandbox }, output.Lines);
    }

    /// <summary>The base with the literal its slow theorem unfolds a billion times.</summary>
    private string Deep(string folder)
    {
        return Copy(folder, path => ProofReplayDoctor.OtherLiteral(m_base, path, "377", "1000000000"));
    }

    private static string Copy(string folder, Action<string> write)
    {
        var path = Path.Combine(folder, "export.ndjson");
        write(path);
        return path;
    }

    private static string Escaped(string path)
    {
        return path.Replace("\\", "\\\\", StringComparison.Ordinal);
    }

    #endregion
}
