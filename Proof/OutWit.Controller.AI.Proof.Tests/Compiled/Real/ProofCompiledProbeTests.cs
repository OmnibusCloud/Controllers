using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// The small project of core Lean (<c>Compiled/Real/probe.py</c>) on every platform, and the two copies of it whose
/// proofs only Lean's kernel rejects: a lemma added without the kernel, in the root module (which a node replays under a
/// name of its own) and in a leaf. The replay rejects exactly that module, under its own name, and accepts every other;
/// the export passes the pre-check and the statement check, which run no kernel, which is why the modules are replayed;
/// and <c>lake comparator</c> on the same exports rejects them by its kernel. A manifest that names a module the
/// revision's library or toolchain holds is refused by both activities before any program runs.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.PROBE)]
[NonParallelizable]
public sealed class ProofCompiledProbeTests
{
    #region Constants

    private const string PROJECT = "probe";

    private static readonly string[] MODULES = ["Probe", "Probe.Basic", "Probe.Basic.Leaf", "Probe.Main"];

    /// <summary>The kernel's rejection of each copy's lemma, as the node keeps it, the same on the three platforms.</summary>
    private static readonly Dictionary<string, string> REJECTIONS = new(StringComparer.Ordinal)
    {
        ["Probe.rootFact"] = "uncaught exception: while replaying declaration 'Probe.rootFact': (kernel) declaration type mismatch, 'Probe.rootFact' has type Eq 3 3 "
            + "but it is expected to have type Eq 2 2",
        ["Probe.leafFact"] = "uncaught exception: while replaying declaration 'Probe.leafFact': (kernel) declaration type mismatch, 'Probe.leafFact' has type Eq 5 5 "
            + "but it is expected to have type Eq 4 4"
    };

    /// <summary>What <c>lake comparator</c> says when its kernel rejects a solution's export, and when it accepts one.</summary>
    private const string COMPARATOR_REJECTS = "error: Lean default exited with 1";

    private const string COMPARATOR_ACCEPTS = "Your solution is okay!";

    #endregion

    #region Probe Tests

    [TestCase(ProofCompiledKit.HONEST, "", "")]
    [TestCase("rejected-root", "Probe", "Probe.rootFact")]
    [TestCase("rejected-leaf", "Probe.Basic.Leaf", "Probe.leafFact")]
    public async Task OnlyTheKernelRejectsAProofItWasNotShownTest(string variant, string module, string lemma)
    {
        using var rig = ProofCompiledRig.Require();
        var kit = rig.Kit(PROJECT, variant);
        var sandbox = rig.Sandbox();
        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, null));
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, null));
        var rows = replay.FaultCode.Length == 0 ? rig.Rows(replay) : [];

        var folder = Path.Combine(rig.Work, "probe-" + variant);
        Directory.CreateDirectory(folder);
        var challenge = Path.Combine(folder, "challenge.ndjson");
        ProofExportPacking.Unpack(kit.Challenge, challenge, kit.ChallengeBytes, CancellationToken.None);
        var solution = Path.Combine(folder, "solution.ndjson");
        if (export.Export is { } made)
            ProofExportPacking.Unpack(rig.Blobs.PathOf(made.BlobId), solution, made.Bytes, CancellationToken.None);

        var (execution, outcome, message) = export.Export is { } written
            ? rig.Comparator(kit, new ProofConfirmExport { Path = solution, Sha256 = written.Sha256, Bytes = written.Bytes }, challenge, folder)
            : ("", "", "");
        rig.Record($"probe-{variant}-{ProofProfilePlatforms.Current}", new
        {
            variant, platform = ProofProfilePlatforms.Current, what = kit.What,
            export = new
            {
                export.FaultCode, export.Execution, export.Refusal, export.Message, sha256 = export.Export?.Sha256, bytes = export.Export?.Bytes,
                precheck = export.Precheck?.Verdict, check = export.CheckOutcome, export.CheckExecution, export.CheckMessage, export.AxiomsUsed, export.Sandbox
            },
            replay = new
            {
                replay.FaultCode, replay.Execution, replay.Outcome, replay.Refusal, replay.Modules, replay.Accepted, replay.Rejected, replay.Sandbox,
                rows = rows.Select(row => new { row.Module, row.Execution, row.Outcome, row.Refusal, row.ExitCode, row.Message })
            },
            comparator = new { execution, outcome, message }
        });

        Assert.Multiple(() =>
        {
            Assert.That((export.FaultCode, export.Execution, export.Refusal), Is.EqualTo(("", ProofResultWords.COMPLETED, "")), export.Message);
            Assert.That((export.Sandbox, replay.Sandbox), Is.EqualTo((sandbox, sandbox)), "the programs ran in the sandbox the probe found");
            Assert.That(export.Precheck?.Verdict, Is.EqualTo(ProofResultWords.ACCEPTED), "the pre-check reads the export, and has no kernel");
            Assert.That((export.CheckOutcome, export.CheckExecution, export.CheckMessage), Is.EqualTo((ProofRunWords.PASSED, ProofResultWords.COMPLETED, (string?)null)),
                "the statement check runs no kernel, so it passes the copy");
            Assert.That(export.AxiomsUsed, Is.EqualTo(new[] { "propext" }), "the comparator's own usedAxioms over the export, which holds propext as a target");
            Assert.That(rows.Select(row => row.Module), Is.EquivalentTo(MODULES), "each module replayed exactly once");
            if (module.Length == 0)
            {
                Assert.That((replay.Execution, replay.Outcome, replay.Accepted), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, MODULES.Length)));
                Assert.That((execution, outcome, message), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, COMPARATOR_ACCEPTS)));
                return;
            }

            Assert.That((replay.Execution, replay.Outcome, replay.Rejected, replay.Accepted), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, 1, MODULES.Length - 1)));
            var rejected = rows.Single(row => row.Module == module);
            Assert.That((rejected.Execution, rejected.Outcome, rejected.Refusal, rejected.ExitCode), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "", (int?)1)));
            Assert.That(rejected.Message, Is.EqualTo(REJECTIONS[lemma]), "the kernel's rejection of the lemma");
            Assert.That(rejected.Message, Does.Not.Contain(ProofCompiledReplay.ALIAS), "under the module's own name");
            Assert.That(rows.Where(row => row.Module != module).Select(row => row.Outcome), Is.All.EqualTo(ProofResultWords.ACCEPTED), "every other module accepted");
            Assert.That((execution, outcome, message), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, COMPARATOR_REJECTS)),
                "the comparator's kernel rejects the same export");
        });
    }

    [TestCase("library")]
    [TestCase("toolchain")]
    public async Task AModuleTheRevisionHoldsIsRefusedBeforeAnyProgramRunsTest(string where)
    {
        using var rig = ProofCompiledRig.Require();
        var kit = rig.Kit(PROJECT);
        var held = where == "toolchain" ? "Init.Prelude" : await LibraryModuleAsync(rig);
        List<ProofReplayManifestModuleData> listed = [.. kit.Modules, new ProofReplayManifestModuleData { Module = held, Olean = kit.Modules[0].Olean }];

        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, null, listed: listed));
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, null, listed: listed));
        var sentence = $"{ProofCompiledHeldModules.SENTENCE}: {ProofCompiledRefusal.Shown(held)}";
        rig.Record($"probe-held-{where}-{ProofProfilePlatforms.Current}", new { held, export.Refusal, export.Message, replay = replay.Refusal, replayMessage = replay.Message });

        Assert.Multiple(() =>
        {
            Assert.That((export.FaultCode, export.Execution, export.Refusal, export.Message), Is.EqualTo(("", ProofResultWords.COMPLETED, ProofCompiledWords.COMPILED_INVALID, sentence)));
            Assert.That(export.Steps.Select(step => step.Step), Is.EqualTo(new[] { ProofCompiledWords.STEP_UNPACK }), "no program ran");
            Assert.That((replay.FaultCode, replay.Execution, replay.Refusal, replay.Message), Is.EqualTo(("", ProofResultWords.COMPLETED, ProofCompiledWords.COMPILED_INVALID, sentence)));
            Assert.That(replay.Steps.Select(step => step.Step), Is.EqualTo(new[] { ProofCompiledWords.STEP_UNPACK }), "no program ran");
        });
    }

    #endregion

    #region Tools

    /// <summary>A module of Mathlib that the check profile's library holds: the first of its compiled files, by name.</summary>
    private static async Task<string> LibraryModuleAsync(ProofCompiledRig rig)
    {
        using var answer = await rig.Node.PrepareAsync(null, null, rig.Log, CancellationToken.None);
        var root = answer.Setup!.SearchPath[0];
        var file = Directory.EnumerateFiles(Path.Combine(root, "Mathlib"), "*.olean", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path))
            .Order(StringComparer.Ordinal)
            .First();
        return file[..^".olean".Length].Replace(Path.DirectorySeparatorChar, '.').Replace('/', '.');
    }

    #endregion
}
