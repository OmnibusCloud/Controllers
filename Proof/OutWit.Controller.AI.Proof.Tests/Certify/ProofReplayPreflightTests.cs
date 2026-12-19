using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The bounded preflight of a <c>replay</c>: an honest submission of either form is runnable, its profile and its caps
/// stated; each refusal (native code allowed, <c>stages</c> given to the export form, a solution module the compiled
/// form does not list, theorems that differ, a blob that is not the one named, a cap past the ceilings) leaves it not
/// runnable with its sentence, and the honest neighbour of each stays runnable.
/// </summary>
[TestFixture]
public sealed class ProofReplayPreflightTests
{
    #region Fields

    private string m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), "proof-replay-preflight-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_folder);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    #endregion

    #region Honest Tests

    [TestCase(ProofRunWords.EXPORT, true, ProofProfileState.Pinned)]
    [TestCase(ProofRunWords.COMPILED, true, ProofProfileState.Pinned)]
    [TestCase(ProofRunWords.COMPILED, false, ProofProfileState.ToMake)]
    public void AnHonestSubmissionIsRunnableTest(string form, bool pinned, ProofProfileState profile)
    {
        var data = Preflight(ProofReplayDrive.Submission(form, pinned), new ProofReplayOptionsData { Stages = form == ProofRunWords.COMPILED ? ProofStages.Both : ProofStages.Full });

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.True, ProofReplayPreflight.Refusal(data));
            Assert.That(data.ProfileState, Is.EqualTo(profile));
            Assert.That(data.Caps, Is.Not.Empty, "the caps the copies will run under");
            Assert.That(data.Messages, Is.EqualTo(new[] { ProofReplayPreflight.READ_ONLY_THE_BOUNDED }));
        });
    }

    #endregion

    #region Refusal Tests

    [TestCase(true, false)]
    [TestCase(false, true)]
    public void NativeCodeIsRefusedTest(bool allowNative, bool runnable)
    {
        var data = Preflight(ProofReplayDrive.Submission(), new ProofReplayOptionsData { AllowNative = allowNative });

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.OptionProblems.Contains(ProofReplayPreflight.NATIVE_REFUSED), Is.EqualTo(allowNative));
        });
    }

    [TestCase(ProofRunWords.EXPORT, ProofStages.Fast, false)]
    [TestCase(ProofRunWords.EXPORT, ProofStages.Both, false)]
    [TestCase(ProofRunWords.EXPORT, ProofStages.Full, true)]
    [TestCase(ProofRunWords.COMPILED, ProofStages.Fast, true)]
    public void StagesAreTheCompiledFormsAloneTest(string form, ProofStages stages, bool runnable)
    {
        var data = Preflight(ProofReplayDrive.Submission(form), new ProofReplayOptionsData { Stages = stages });

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.OptionProblems.Contains(ProofReplayPreflight.STAGES_OF_EXPORT), Is.EqualTo(!runnable));
        });
    }

    [TestCase("Sample.Other", false)]
    [TestCase("Sample.M5", true)]
    public void TheSolutionModuleIsOneOfTheModulesTest(string module, bool runnable)
    {
        var data = Preflight(ProofReplayDrive.Submission(ProofRunWords.COMPILED, change: (manifest, _) => ((Dictionary<string, object?>)manifest["compiled"]!)["solution_module"] = module),
            new ProofReplayOptionsData());

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.ManifestProblems.Any(problem => problem.Contains("solution_module", StringComparison.Ordinal)), Is.EqualTo(!runnable));
        });
    }

    [TestCase("another_theorem", false)]
    [TestCase(ProofReplayDrive.THEOREM, true)]
    public void TheChallengesTheoremsAreTheManifestsTest(string theorem, bool runnable)
    {
        var data = Preflight(ProofReplayDrive.Submission(change: (_, challenge) =>
        {
            challenge["theorems"] = new[] { theorem };
            challenge["modules"] = new[] { new Dictionary<string, object?> { ["name"] = "Sample.Challenge", ["text"] = $"import Mathlib\n\ntheorem {theorem} : True := sorry\n" } };
        }), new ProofReplayOptionsData());

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.ManifestProblems.Contains(ProofReplayPreflight.THEOREMS_DIFFER), Is.EqualTo(!runnable));
        });
    }

    [TestCase(1, false)]
    [TestCase(0, true)]
    public void TheBlobIsTheOneTheManifestNamesTest(int extra, bool runnable)
    {
        var (manifest, challenge, project) = ProofReplayDrive.Submission();
        var data = Preflight((manifest, challenge, [.. project, .. new byte[extra]]), new ProofReplayOptionsData());

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.BlobSha256Matches, Is.EqualTo(runnable));
            Assert.That(data.ManifestProblems.Contains(ProofReplayPreflight.BLOB_DIFFERS), Is.EqualTo(!runnable));
        });
    }

    [TestCase(16L << 30, false)]
    [TestCase(1_000_000L, true)]
    public void ACapPastTheCeilingsIsRefusedBeforeAnythingIsSentTest(long bytes, bool runnable)
    {
        var data = Preflight(ProofReplayDrive.Submission(change: (manifest, _) => ((Dictionary<string, object?>)manifest["export"]!)["bytes"] = bytes), new ProofReplayOptionsData());

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.EqualTo(runnable));
            Assert.That(data.ManifestProblems.Any(problem => problem.Contains("cap_over_ceiling", StringComparison.Ordinal)), Is.EqualTo(!runnable), string.Join(" | ", data.ManifestProblems));
        });
    }

    [Test]
    public void NoInputThrowsTest()
    {
        var (_, challenge, project) = ProofReplayDrive.Submission();
        var data = Preflight(("{ not json"u8.ToArray(), challenge, project), new ProofReplayOptionsData());

        Assert.Multiple(() =>
        {
            Assert.That(data.Runnable, Is.False);
            Assert.That(ProofReplayPreflight.Refusal(data), Does.StartWith("The replay is not run: "));
        });
    }

    #endregion

    #region Tools

    private ProofReplayPreflightData Preflight((byte[] Manifest, byte[] Challenge, byte[] Project) submission, ProofReplayOptionsData options)
    {
        var manifest = Path.Combine(m_folder, "manifest.json");
        var challenge = Path.Combine(m_folder, "challenge.json");
        var project = Path.Combine(m_folder, "project.bin");
        File.WriteAllBytes(manifest, submission.Manifest);
        File.WriteAllBytes(challenge, submission.Challenge);
        File.WriteAllBytes(project, submission.Project);
        return ProofReplayPreflight.Of(manifest, challenge, project, options).Data;
    }

    #endregion
}
