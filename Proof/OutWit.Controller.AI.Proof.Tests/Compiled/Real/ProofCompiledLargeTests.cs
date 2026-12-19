using System.Globalization;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// The shorter RH/GRH formalization (compact edition) in the compiled form on a 16 GB Linux runner, the tier's edge: its
/// export from the compiled files is the one its verification report publishes, the comparator's statement check passes
/// it, and every one of its modules is replayed by Lean's kernel and accepted. The job somebody starts by hand builds the
/// project (about two hours) and makes its revision's replay profile first. Every step's seconds and the peaks of its
/// process trees are written where the workflow keeps them.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.LARGE)]
[NonParallelizable]
public sealed class ProofCompiledLargeTests
{
    #region Constants

    private const string PROJECT = "grh";

    #endregion

    #region Large Tests

    [Test]
    public async Task TheLargeProjectIsExportedCheckedAndReplayedTest()
    {
        using var rig = ProofCompiledRig.Require();
        var kit = rig.Kit(PROJECT);
        var profile = await rig.ProfileAsync();
        Assert.That(profile, Is.Not.Null, "the job made the revision's replay profile first");

        var export = await rig.ExportAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.EXPORT_COMPILED, profile, caps: new ProofCapsData { WallSeconds = 3 * 3600 }));
        rig.Record("grh-export", new
        {
            export.FaultCode, export.FaultMessage, export.Execution, export.Refusal, export.Message, sha256 = export.Export?.Sha256, bytes = export.Export?.Bytes,
            blob_bytes = export.Export?.BlobBytes, precheck = export.Precheck?.Verdict, constants = export.Precheck?.Constants, lines = export.Precheck?.Lines,
            check = export.CheckOutcome, export.CheckMessage, export.AxiomsUsed, steps = export.Steps.Select(step => new { step.Step, step.Seconds, step.PeakBytes })
        });

        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, profile, caps: new ProofCapsData { WallSeconds = 4 * 3600 }));
        var rows = replay.FaultCode.Length == 0 ? rig.Rows(replay) : [];
        var seconds = rows.Select(row => row.Seconds ?? 0).Order().ToList();
        rig.Record("grh-replay", new
        {
            platform = ProofProfilePlatforms.Current, replay.FaultCode, replay.FaultMessage, replay.Execution, replay.Outcome, replay.Refusal, replay.Modules, replay.Accepted,
            replay.Rejected, replay.LoadErrors, replay.NotCompleted, replay.Seconds, replay.PeakBytes, steps = replay.Steps.Select(step => new { step.Step, step.Seconds, step.PeakBytes }),
            module_seconds = new { sum = seconds.Sum(), median = seconds.Count == 0 ? 0 : seconds[seconds.Count / 2], max = seconds.LastOrDefault() },
            not_accepted = rows.Where(row => row.Outcome != ProofResultWords.ACCEPTED).Take(20).Select(row => new { row.Module, row.Execution, row.Outcome, row.Refusal, row.Message })
        });

        Assert.Multiple(() =>
        {
            Assert.That((export.FaultCode, export.Execution, export.Refusal), Is.EqualTo(("", ProofResultWords.COMPLETED, "")), export.Message);
            Assert.That(export.Export?.Sha256, Is.EqualTo(ProofCompiledPins.Of(PROJECT, "EXPORT_SHA256")), "the export is the one the verification report publishes");
            Assert.That(export.Export?.Bytes, Is.EqualTo(long.Parse(ProofCompiledPins.Of(PROJECT, "EXPORT_BYTES"), CultureInfo.InvariantCulture)));
            Assert.That(export.CheckOutcome, Is.EqualTo(ProofRunWords.PASSED), export.CheckMessage);
            Assert.That((replay.FaultCode, replay.Execution, replay.Outcome), Is.EqualTo(("", ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)));
            Assert.That(replay.Accepted, Is.EqualTo(kit.Modules.Count), "every module of the manifest accepted");
        });
    }

    #endregion
}
