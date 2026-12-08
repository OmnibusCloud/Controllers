using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// Every doctored copy of the projects (another wording, a constant that shadows the statement's, a definition the
/// statement uses changed, an axiom of the project's, a lemma proved by <c>sorry</c>, the theorem removed): Lean's
/// kernel accepts every module the change reaches, and the export's statement check refuses the copy with the outcome
/// and the message <c>lake comparator</c> of the pinned toolchain gives on the same two exports, run beside it. The
/// day a toolchain closes <c>import all</c> to the program of the check, this test says so. A removed theorem is
/// refused by the pre-check (<c>theorem_missing</c>), before any check, as the documents have it; the comparator says
/// the constant is not found.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.DOCTORED)]
[NonParallelizable]
public sealed class ProofCompiledDoctoredTests
{
    #region Doctored Tests

    [TestCase("pfr", "wording")]
    [TestCase("pfr", "shadow")]
    [TestCase("pfr", "axiom")]
    [TestCase("pfr", "removed")]
    [TestCase("pfr", "sorry")]
    [TestCase("carleson", "wording")]
    [TestCase("carleson", "shadow")]
    [TestCase("carleson", "axiom")]
    [TestCase("carleson", "removed")]
    [TestCase("carleson", "sorry")]
    [TestCase("carleson", "definition")]
    public async Task ADoctoredCopyIsReplayedAndItsStatementRefusedAsTheComparatorRefusesItTest(string name, string variant)
    {
        using var rig = ProofCompiledRig.Require();
        var kit = rig.Kit(name, variant);
        var sandbox = rig.Sandbox();
        var profile = kit.Mathlib == ProofProfilePins.MATHLIB_COMMIT ? null : await rig.ProfileAsync();
        var replay = await rig.ReplayAsync(await kit.PackageAsync(rig.Blobs, ProofResultWords.FAST, profile, kit.Affected));

        var folder = Path.Combine(rig.Work, "doctored-" + name + "-" + variant);
        var replayProfile = profile == null ? null : ProofProfileReplay.Of(ProofCompiledInputs.ReadProfile(rig.Blobs.PathOf(profile.BlobId)), ProofProfilePlatforms.Current, out _);
        using var held = await rig.Node.PrepareAsync(replayProfile, null, rig.Log, CancellationToken.None);
        Assert.That(held.Reason, Is.Empty);
        var files = ProofCompiledFiles.Of(kit.Modules, out var problem)!;
        Assert.That(problem, Is.Null);
        Directory.CreateDirectory(Path.Combine(folder, "files"));
        ProofCompiledArchive.Unpack(Path.Combine(kit.Folder, "compiled.zip"), files, Path.Combine(folder, "files"), CancellationToken.None);
        var challenge = Path.Combine(folder, "challenge.ndjson");
        ProofExportPacking.Unpack(kit.Challenge, challenge, kit.ChallengeBytes, CancellationToken.None);

        var result = ProofCompiledExport.Run(new ProofCompiledExportRequest
        {
            Revision = held.Setup!, Checker = held.Checker!, Files = Path.Combine(folder, "files"), Folder = Path.Combine(folder, "export"), SolutionModule = kit.SolutionModule,
            Theorems = kit.Theorems, Policy = ProofConfirmPolicy.STANDARD, Lean = kit.Lean, LeanGithash = kit.LeanGithash, Challenge = challenge,
            ChallengeBytes = kit.ChallengeBytes, WallCap = TimeSpan.FromHours(1), Means = OperatingSystem.IsLinux() ? rig.Node.Means() : null
        }, rig.Node.Admission, CancellationToken.None);

        var (execution, outcome, message) = rig.Comparator(kit, new ProofConfirmExport { Path = result.Path, Sha256 = result.Sha256, Bytes = result.Bytes }, challenge, folder);
        rig.Record($"doctored-{name}-{variant}", new
        {
            project = name, variant, what = kit.What, affected = kit.Affected.Count,
            replay = new { replay.FaultCode, replay.Execution, replay.Outcome, replay.Modules, replay.Accepted, replay.Seconds },
            export = new { result.Execution, result.Refusal, result.Message, result.Sha256, result.Bytes, precheck = result.Precheck?.Verdict },
            check = new { result.Check?.Execution, result.Check?.Outcome, result.Check?.Message, result.Check?.Seconds, result.Check?.PeakMemory, result.Check?.Sandbox },
            sandbox = new { export = result.Sandbox, replay = replay.Sandbox },
            comparator = new { execution, outcome, message }
        });

        Assert.Multiple(() =>
        {
            Assert.That((replay.FaultCode, replay.Execution, replay.Outcome), Is.EqualTo(("", ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)), "the kernel accepts every module the change reaches");
            Assert.That(replay.Accepted, Is.EqualTo(kit.Affected.Count));
            Assert.That((result.Sandbox, replay.Sandbox, result.Check?.Sandbox ?? sandbox), Is.EqualTo((sandbox, sandbox, sandbox)), "the programs ran in the sandbox the probe found");
            Assert.That(result.Execution, Is.EqualTo(ProofResultWords.COMPLETED), result.Message);
            Assert.That(execution, Is.EqualTo(ProofResultWords.COMPLETED), "the comparator judged the two exports: " + message);
            if (variant == "removed")
            {
                Assert.That(result.Refusal, Is.EqualTo(ProofExportCodes.THEOREM_MISSING), "the pre-check refuses an export without its theorem");
                Assert.That(result.Check, Is.Null, "no check runs on an export the pre-check refused");
                Assert.That(outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH));
            }
            else
            {
                Assert.That(result.Refusal, Is.Empty);
                Assert.That(outcome, Is.AnyOf(ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.AXIOMS_REFUSED), "the comparator refuses the copy");
                Assert.That((result.Check?.Outcome, result.Check?.Message), Is.EqualTo(((string?)outcome, (string?)message)), "the check's outcome and message are the comparator's");
            }
        });
    }

    #endregion
}
