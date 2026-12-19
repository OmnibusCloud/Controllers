using System.Globalization;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// The honest projects through the compiled form on every platform, as a node does it: PFR on the check profile's
/// revision and Carleson on another one, whose replay profile the workflow made on two machines and this node takes by
/// key. The export a node makes from the compiled files is the one the project's own build exports (pinned), the
/// comparator's statement check passes it with the standard axioms, and every module of the manifest is replayed by
/// Lean's kernel, once, and accepted. What each step took is written where the workflow keeps it.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.COMPILED)]
[NonParallelizable]
public sealed class ProofCompiledKitTests
{
    #region Constants

    /// <summary>The variable that names the project a job runs: each in a job of its own, so that a runner holds one revision's files.</summary>
    public const string KIT_VARIABLE = "PROOF_COMPILED_KIT";

    #endregion

    #region Kit Tests

    [Test]
    public async Task AnHonestProjectIsExportedCheckedAndReplayedTest()
    {
        using var rig = ProofCompiledRig.Require();
        var name = Environment.GetEnvironmentVariable(KIT_VARIABLE);
        Assert.That(name, Is.Not.Null.And.Not.Empty, $"the workflow names the project ({KIT_VARIABLE})");
        var kit = rig.Kit(name!);
        var profile = await rig.ProfileAsync();
        if (kit.Mathlib != ProofProfilePins.MATHLIB_COMMIT)
            Assert.That(profile, Is.Not.Null, "a project of another revision is taken with that revision's replay profile");

        var replayed = kit.Mathlib == ProofProfilePins.MATHLIB_COMMIT ? null : profile;
        var sandbox = rig.Sandbox();
        var prepared = await rig.PrepareAsync(replayed);
        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, replayed));
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, replayed));
        var rows = replay.FaultCode.Length == 0 ? rig.Rows(replay) : [];

        rig.Record($"{name}-{ProofProfilePlatforms.Current}", new
        {
            project = name,
            platform = ProofProfilePlatforms.Current,
            prepare = new
            {
                prepared.Prepared, prepared.FaultCode, prepared.FaultMessage, prepared.Seconds, prepared.FetchedBytes,
                steps = prepared.Steps.Select(step => new { step.Part, step.Stage, step.Seconds, step.Bytes, step.Files, step.PeakBytes })
            },
            export = new
            {
                export.FaultCode, export.FaultMessage, export.Execution, export.Refusal, export.Message, sha256 = export.Export?.Sha256, bytes = export.Export?.Bytes,
                blob_bytes = export.Export?.BlobBytes, precheck = export.Precheck?.Verdict, constants = export.Precheck?.Constants, check = export.CheckOutcome,
                export.CheckMessage, export.AxiomsUsed, export.Sandbox, steps = export.Steps.Select(step => new { step.Step, step.Seconds, step.PeakBytes })
            },
            replay = new
            {
                replay.FaultCode, replay.FaultMessage, replay.Execution, replay.Outcome, replay.Refusal, replay.Modules, replay.Accepted, replay.Rejected, replay.LoadErrors,
                replay.NotCompleted, replay.Seconds, replay.PeakBytes, replay.Sandbox, steps = replay.Steps.Select(step => new { step.Step, step.Seconds, step.PeakBytes }),
                median = Median(rows.Select(row => row.Seconds ?? 0)), slowest = rows.Max(row => row.Seconds), largest = rows.Max(row => row.PeakBytes),
                not_accepted = rows.Where(row => row.Outcome != ProofResultWords.ACCEPTED).Take(20).Select(row => new { row.Module, row.Execution, row.Outcome, row.Refusal, row.Message })
            }
        });

        Assert.Multiple(() =>
        {
            Assert.That((prepared.Prepared, prepared.FaultMessage), Is.EqualTo((ProofPreparationData.PROFILE, "")), "the node made itself ready");
            Assert.That((export.FaultCode, export.FaultMessage), Is.EqualTo(("", "")), "the node worked on the export's package");
            Assert.That((export.Execution, export.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, "")), export.Message);
            Assert.That(export.Precheck?.Verdict, Is.EqualTo(ProofResultWords.ACCEPTED));
            Assert.That(export.Export?.Sha256, Is.EqualTo(ProofCompiledPins.Of(name!, "EXPORT_SHA256")), "the export is the one the project's own build exports");
            Assert.That(export.Export?.Bytes, Is.EqualTo(long.Parse(ProofCompiledPins.Of(name!, "EXPORT_BYTES"), CultureInfo.InvariantCulture)));
            Assert.That((export.CheckOutcome, export.CheckExecution, export.CheckMessage), Is.EqualTo((ProofRunWords.PASSED, ProofResultWords.COMPLETED, (string?)null)));
            Assert.That(export.AxiomsUsed, Is.EqualTo(new[] { "Classical.choice", "Quot.sound", "propext" }));

            Assert.That((export.Sandbox, replay.Sandbox), Is.EqualTo((sandbox, sandbox)), "the programs ran in the sandbox the probe found");
            Assert.That((replay.FaultCode, replay.FaultMessage), Is.EqualTo(("", "")), "the node worked on the replay's package");
            Assert.That((replay.Execution, replay.Outcome, replay.Refusal), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, "")));
            Assert.That((replay.Modules, replay.Accepted), Is.EqualTo((kit.Modules.Count, kit.Modules.Count)), "every module of the manifest accepted");
            Assert.That(rows.Select(row => row.Module), Is.EquivalentTo(kit.Modules.Select(module => module.Module)), "each module replayed exactly once");
        });
    }

    #endregion

    #region Tools

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }

    #endregion
}
