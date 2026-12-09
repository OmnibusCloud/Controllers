using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// A revision's replay profile made on a node with Mathlib's own tool, as <c>Proof.MakeProfile</c> makes it (the
/// project the workflow names: Carleson's revision on two machines whose documents the workflow then holds equal, the
/// RH/GRH project's in its own job): the release by GitHub's digest, the tool at the revision, the files unpacked into
/// the store. The node then holds the library its document names, whole, under the document's manifest. The document,
/// as it travels and as a lab reads it, is written where the workflow keeps it.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.MAKE)]
[NonParallelizable]
public sealed class ProofProfileMakeRealTests
{
    #region Constants

    /// <summary>The variable that names the project whose revision's profile is made.</summary>
    public const string PROJECT_VARIABLE = "PROOF_COMPILED_MAKE";

    /// <summary>
    /// The variable that names GitHub's description of the release, as the workflow asked for it with its own token:
    /// GitHub answers 403 to the unauthenticated asks of a runner's shared address once their hourly bound is spent.
    /// The node takes it as it takes GitHub's answer, and holds the archive it fetches to the digest it states.
    /// </summary>
    public const string RELEASE_VARIABLE = "PROOF_COMPILED_RELEASE";

    #endregion

    #region Make Tests

    [Test]
    public async Task AReplayProfileIsMadeWithMathlibsToolAndHeldTest()
    {
        using var rig = ProofCompiledRig.Require(needsData: false);
        var project = Environment.GetEnvironmentVariable(PROJECT_VARIABLE) is { Length: > 0 } named ? named : "carleson";
        var request = new ProofProfileRequestData
        {
            Ticket = ProofTickets.New(), RequiredControllerVersion = ControllerBuildInfo.VERSION, Lean = ProofCompiledPins.Of(project, "LEAN"),
            LeanGithash = ProofCompiledPins.Of(project, "LEAN_GITHASH"), Mathlib = ProofCompiledPins.Of(project, "MATHLIB")
        };

        var folder = Path.Combine(rig.Work, "make");
        Directory.CreateDirectory(folder);
        using var server = new ProofProfileServer();
        var release = Environment.GetEnvironmentVariable(RELEASE_VARIABLE) is { Length: > 0 } described && File.Exists(described)
            ? server.Serve("release.json", new ProofProfileServerFile(described))
            : null;
        var made = await new ProofProfileMakeTask(rig.Node, rig.Blobs, rig.Log, release).RunAsync(request, folder, null, CancellationToken.None);
        foreach (var line in rig.Log.Lines)
            TestContext.Out.WriteLine(line.Text);

        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo(("", "")));
        var document = Path.Combine(rig.Out, ProofProfileMakeTask.DOCUMENT);
        File.Copy(rig.Blobs.PathOf(made.Profile!.BlobId), document, overwrite: true);
        var profile = ProofCompiledInputs.ReadProfile(document);
        await using (var json = File.Create(Path.Combine(rig.Out, "profile.json")))
            ProofProfileWriter.Write(json, profile);

        var replay = ProofProfileReplay.Of(profile, ProofProfilePlatforms.Current, out var problem);
        var library = replay == null ? null : rig.Node.Store.Find(new ProofProfilePartCache(replay, ProofProfilePartKind.Release), out _);
        rig.Record("make-" + ProofProfilePlatforms.Current, new
        {
            project, platform = ProofProfilePlatforms.Current, made.Seconds, made.FetchedBytes, made.LtarFiles, made.LtarBytes, made.EnvironmentFiles, made.EnvironmentBytes,
            manifest = profile.Environment.ManifestSha256, document = made.Profile.Sha256, document_bytes = made.Profile.Bytes,
            steps = made.Steps.Select(step => new { step.Part, step.Stage, step.Seconds, step.Bytes, step.Files, step.PeakBytes }),
            held = library != null
        });

        Assert.Multiple(() =>
        {
            Assert.That(problem, Is.Null, "the document is one a node takes");
            Assert.That(made.LtarFiles, Is.GreaterThan(0));
            Assert.That(profile.Lean.Archives, Has.Count.EqualTo(3), "the release's archive of every platform, by GitHub's digest");
            Assert.That(library, Is.Not.Null, "the node holds the library it made, whole, under the document's manifest");
        });
    }

    #endregion
}
