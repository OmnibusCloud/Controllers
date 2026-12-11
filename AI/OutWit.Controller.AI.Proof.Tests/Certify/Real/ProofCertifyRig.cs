using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Compiled.Real;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Controller.AI.Proof.Tests.Replay.Real;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Certify.Real;

/// <summary>
/// A whole replay with Lean as the build server runs it: the engine with nodes of their own ids in this process (all of
/// them this one machine, which makes the profile ready once in its store), the real Grid, and <c>ProofReplay</c> as the
/// controller ships it, given a kit's manifest, challenge and project as a lab gives them. What the run's certificate,
/// report, integrity document and provenance say is held to their schemas and to each other, and recorded with the
/// run's seconds where the workflow keeps it.
/// </summary>
internal sealed class ProofCertifyRig : IDisposable
{
    #region Constants

    /// <summary>The honest kit in both forms and every <c>stages</c>: on every platform.</summary>
    public const string CATEGORY = "LeanCertify";

    /// <summary>Another revision, its profile made and settled first: on Linux.</summary>
    public const string REVISION = "LeanCertifyRevision";

    /// <summary>The doctored set through the whole script: on Linux.</summary>
    public const string DOCTORED = "LeanCertifyDoctored";

    /// <summary>The pre-check's axioms beside the statement check's, on the projects and their doctored copies: on Linux.</summary>
    public const string AXIOMS = "LeanCertifyAxioms";

    /// <summary>The variable that names the engine's folder: its blobs and its temp storage, where the node's store lies.</summary>
    public const string ROOT_VARIABLE = "PROOF_CERTIFY_ROOT";

    /// <summary>The variable that names the folder of the challenges challenges.py wrote.</summary>
    public const string CHALLENGES_VARIABLE = "PROOF_CERTIFY_CHALLENGES";

    /// <summary>The variable that names the folder of what the runs said.</summary>
    public const string OUT_VARIABLE = "PROOF_CERTIFY_OUT";

    /// <summary>The variable that names the folder revision.py wrote: a small project of core Lean on another revision's Lean.</summary>
    public const string REVISION_VARIABLE = "PROOF_CERTIFY_REVISION";

    /// <summary>The nodes of the engine: three, so that a package sent again finds three machines.</summary>
    public const int NODES = 3;

    /// <summary>How a node's line about a copy of a challenge's export starts.</summary>
    private const string CHALLENGE_LINE = "Proof: a challenge";

    /// <summary>The words before the sandbox a node names at the end of that line.</summary>
    private const string SANDBOX_WORDS = "its programs in the sandbox ";

    private static readonly JsonSerializerOptions INDENTED = new() { WriteIndented = true };

    #endregion

    #region Fields

    private readonly ProofProfileServer? m_releases;

    #endregion

    #region Constructors

    private ProofCertifyRig(string root, string challenges, string output)
    {
        Challenges = challenges;
        Out = output;
        Directory.CreateDirectory(output);

        // A runner below what a node's admission takes a process of a library on (a 7 GB macOS runner) is let run one
        // at a time, as the tests of the compiled form let it.
        // GitHub's description of a release, as the workflow asked for it with its own token (GitHub answers 403 to the
        // unauthenticated asks of a runner's shared address once their hourly bound is spent), served to the nodes that
        // make a profile; the node still holds the archive it fetches to the digest the description states.
        string? releases = null;
        if (Environment.GetEnvironmentVariable(ProofProfileMakeRealTests.RELEASE_VARIABLE) is { Length: > 0 } described && File.Exists(described))
        {
            m_releases = new ProofProfileServer();
            releases = m_releases.Serve("release.json", new ProofProfileServerFile(described));
        }

        var machine = ProofDegreeMachine.Current();
        var settings = ProofDegree.Of(machine).Degree > 0
            ? new ProofNodeSettings { Releases = releases }
            : new ProofNodeSettings { Admission = new ProofDegreeFake(ProofDegreeFake.Mac(cores: machine.Cores, total: 16, available: 15)).Admission(), Releases = releases };
        ProofNode.Give(settings);
        Engine = new ProofEngineRig(root, NODES);
    }

    #endregion

    #region Functions

    /// <summary>The rig of the build server; ignores the test on a developer's machine, where there is no Lean.</summary>
    /// <returns>The rig.</returns>
    public static ProofCertifyRig Require()
    {
        var root = Environment.GetEnvironmentVariable(ROOT_VARIABLE);
        var challenges = Environment.GetEnvironmentVariable(CHALLENGES_VARIABLE);
        var output = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(challenges) || string.IsNullOrEmpty(output))
        {
            var message = $"A whole replay with Lean runs on the build server alone ({ROOT_VARIABLE}, {CHALLENGES_VARIABLE}, {OUT_VARIABLE}).";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        return new ProofCertifyRig(root!, challenges!, output!);
    }

    /// <summary>A challenge challenges.py wrote, as its bytes.</summary>
    /// <param name="name">Its name: <c>pfr</c>, <c>pfr-wording</c>, <c>carleson</c>, <c>probe</c>.</param>
    /// <returns>The document.</returns>
    public byte[] Challenge(string name)
    {
        var path = Path.Combine(Challenges, name + ".json");
        Assert.That(File.Exists(path), Is.True, $"challenges.py wrote {name}.json");
        return File.ReadAllBytes(path);
    }

    /// <summary>
    /// The manifest of an export a kit's project made: its Lean and its Mathlib, its theorems, and the export's blob and
    /// identity, as the submitter declares them.
    /// </summary>
    /// <param name="kit">The kit, as the replay pins name it.</param>
    /// <param name="export">The export's file: packed or plain.</param>
    /// <param name="theorems">The main theorems.</param>
    /// <returns>The manifest's bytes.</returns>
    public static byte[] ExportManifest(string kit, string export, IReadOnlyList<string> theorems)
    {
        var pins = ProofReplayPins.Read();
        var revision = new ProofCertifyRevision(pins.Of(kit, "LEAN"), pins.Of(kit, "LEAN_GITHASH"), ProofCompiledPins.Of(kit.ToLowerInvariant(), "MATHLIB"));
        return ExportManifest(revision, kit, pins.Of(kit, "REPO"), pins.Of(kit, "COMMIT"), pins.Of(kit, "SOLUTION_MODULE"), export, theorems);
    }

    /// <summary>The manifest of an export of any project, as its submitter declares it.</summary>
    /// <param name="revision">The project's Lean and Mathlib.</param>
    /// <param name="name">The project's name.</param>
    /// <param name="url">Its repository.</param>
    /// <param name="commit">Its commit.</param>
    /// <param name="solution">The module the export was made of.</param>
    /// <param name="export">The export's file: packed or plain.</param>
    /// <param name="theorems">The main theorems.</param>
    /// <returns>The manifest's bytes.</returns>
    public static byte[] ExportManifest(ProofCertifyRevision revision, string name, string url, string commit, string solution, string export, IReadOnlyList<string> theorems)
    {
        var (bytes, sha256) = ProofReplayDoctor.Measure(export);
        var packed = export.EndsWith(".zst", StringComparison.Ordinal);
        var manifest = new Dictionary<string, object?>
        {
            ["schema"] = "proof-replay-manifest/1",
            ["form"] = "export",
            ["lean"] = revision.Lean,
            ["lean_githash"] = revision.LeanGithash,
            ["mathlib"] = revision.Mathlib,
            ["project"] = new Dictionary<string, object?> { ["name"] = name, ["url"] = url, ["commit"] = commit },
            ["theorems"] = theorems,
            ["export"] = new Dictionary<string, object?>
            {
                ["blob_sha256"] = ProofPackageCodec.HashFile(export), ["blob_bytes"] = new FileInfo(export).Length, ["compression"] = packed ? "zstd" : "none",
                ["sha256"] = sha256, ["bytes"] = bytes, ["command"] = "lake env leanexport " + solution + " -- " + string.Join(' ', theorems)
            },
            ["sources"] = null
        };

        return JsonSerializer.SerializeToUtf8Bytes(manifest);
    }

    /// <summary>
    /// Runs <c>ProofReplay</c> to its end and holds its documents.
    /// </summary>
    /// <param name="label">What the run is, for the record.</param>
    /// <param name="manifest">The manifest's bytes.</param>
    /// <param name="challenge">The challenge's bytes.</param>
    /// <param name="project">The project blob's file.</param>
    /// <param name="options">The options.</param>
    /// <returns>The certificate.</returns>
    public async Task<JsonElement> RunAsync(string label, byte[] manifest, byte[] challenge, string project, ProofReplayOptionsData options)
    {
        var blobs = Engine.Blobs;
        var parameters = new object[]
        {
            await blobs.UploadBytesAsync(manifest, "manifest.json"), await blobs.UploadBytesAsync(challenge, "challenge.json"), await blobs.UploadFileAsync(project), options
        };

        var watch = Stopwatch.StartNew();
        var job = Engine.Engine.Compile(Engine.ScriptOf("ProofReplay"));
        var task = Engine.Engine.ScheduleProcessing(job);
        var ended = new TaskCompletionSource<IWitProcessingStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        task.ProcessingFinished += (_, _) => ended.SetResult(task.Status!);
        task.Run(parameters);
        await ProofEngineTimeLimit.LiftAsync(Engine.Engine, task.JobId, TimeSpan.FromMinutes(1));
        var status = await ended.Task;
        var seconds = watch.Elapsed.TotalSeconds;

        foreach (var line in Engine.Log.Lines.Select(line => line.Text).Where(line => line.StartsWith("Proof", StringComparison.Ordinal)))
            TestContext.Out.WriteLine("    " + line);

        Engine.AssertKept(job.Variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        var documents = ProofReplayCertify.ALL.ToDictionary(word => word, word => Read(job.Variables, word));
        var certificate = ProofReplayHeld.Hold(documents);
        Engine.AssertNoLeak(documents.Values.Select(document => document.GetRawText()));
        Record(label, seconds, documents);
        HoldSandbox(documents);
        return certificate;
    }

    /// <summary>
    /// On a runner set up with a sandbox (as the workflow names it): every copy of the challenge's export ran its programs
    /// in it, as its node says; and a run that ended in an acceptance names that sandbox alone in its provenance, the
    /// challenge's copies with the verifications'.
    /// </summary>
    /// <param name="documents">The run's documents.</param>
    public void HoldSandbox(IReadOnlyDictionary<string, JsonElement> documents)
    {
        if (Environment.GetEnvironmentVariable(ProofCompiledRig.SANDBOX_VARIABLE) is not { Length: > 0 } sandbox)
            return;

        var challenges = Engine.Log.Lines.Select(line => line.Text).Where(text => text.StartsWith(CHALLENGE_LINE, StringComparison.Ordinal) && text.Contains(SANDBOX_WORDS, StringComparison.Ordinal)).ToList();
        var accepted = documents[ProofReplayCertify.CERTIFICATE].GetProperty("outcome").GetString() == ProofResultWords.ACCEPTED;
        var named = documents[ProofReplayCertify.PROVENANCE].GetProperty("sandboxes").EnumerateArray().Select(word => word.GetString()).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(challenges, Is.Not.Empty.And.All.EndWith(SANDBOX_WORDS + sandbox), "every copy of the challenge's export ran its programs in the runner's sandbox");
            if (accepted)
                Assert.That(named, Is.EqualTo(new[] { sandbox }), "the provenance names the runner's sandbox alone");
        });
    }

    /// <summary>Writes what a run said into the workflow's folder: its four documents and a line of what it came to.</summary>
    /// <param name="label">What the run is.</param>
    /// <param name="seconds">How long it took.</param>
    /// <param name="documents">Its documents.</param>
    public void Record(string label, double seconds, IReadOnlyDictionary<string, JsonElement> documents)
    {
        var platform = ProofProfilePlatforms.Current;
        foreach (var (word, document) in documents)
            File.WriteAllText(Path.Combine(Out, $"{label}-{platform}-{word}.json"), JsonSerializer.Serialize(document, INDENTED));

        var certificate = documents[ProofReplayCertify.CERTIFICATE];
        var line = string.Create(CultureInfo.InvariantCulture, $"{label} {platform}: {ProofReplayHeld.Words(certificate)} in {seconds:F0} s");
        File.AppendAllText(Path.Combine(Out, "certificates.txt"), line + "\n");
        TestContext.Out.WriteLine(line);
    }

    #endregion

    #region Tools

    private JsonElement Read(IWitVariablesCollection variables, string word)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Engine.Blobs.PathOf((Guid)variables[word].Value!)));
        return document.RootElement.Clone();
    }

    #endregion

    #region IDisposable

    /// <summary>The next node asked for is the machine's own again.</summary>
    public void Dispose()
    {
        Engine.Dispose();
        m_releases?.Dispose();
    }

    #endregion

    #region Properties

    /// <summary>The engine and its nodes.</summary>
    public ProofEngineRig Engine { get; }

    /// <summary>The folder of the challenges.</summary>
    public string Challenges { get; }

    /// <summary>The folder of what the runs said.</summary>
    public string Out { get; }

    #endregion
}
