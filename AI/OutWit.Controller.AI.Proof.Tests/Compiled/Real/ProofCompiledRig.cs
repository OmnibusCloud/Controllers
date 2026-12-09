using System.Text.Json;
using MemoryPack;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Statement;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// A node of the build server for the tests of the compiled form: its store (where the workflow wants it), a blob store
/// of the test's own, the projects kits.py packed, the replay profile's document the workflow settled, and a folder the
/// tests write what they measured into, which the workflow keeps. On the hosted Mac, whose 7 GB no node's admission
/// takes a process of a library on, one process at a time is admitted, and the log says so.
/// </summary>
internal sealed class ProofCompiledRig : IDisposable
{
    #region Constants

    /// <summary>The honest projects on every platform.</summary>
    public const string COMPILED = "LeanCompiled";

    /// <summary>The doctored copies, with the comparator beside the check (Linux).</summary>
    public const string DOCTORED = "LeanCompiledDoctored";

    /// <summary>A file cut short, and the caps (Linux).</summary>
    public const string FAULTS = "LeanCompiledFaults";

    /// <summary>A replay profile made with Mathlib's own tool.</summary>
    public const string MAKE = "LeanProfileMake";

    /// <summary>The RH/GRH project (the job somebody starts by hand).</summary>
    public const string LARGE = "LeanCompiledLarge";

    /// <summary>The small project of core Lean and its copies whose proofs the kernel rejects, on every platform.</summary>
    public const string PROBE = "LeanCompiledProbe";

    /// <summary>The sandbox word the programs must run in on this runner (as the replay workflow names it); empty: not held to one.</summary>
    public const string SANDBOX_VARIABLE = "PROOF_REPLAY_SANDBOX";

    /// <summary><c>scope</c> when the programs must run in a systemd scope on this runner.</summary>
    public const string SCOPE_VARIABLE = "PROOF_REPLAY_SCOPE";

    /// <summary>The variable that names the folder of the projects.</summary>
    public const string DATA_VARIABLE = "PROOF_COMPILED_DATA";

    /// <summary>The variable that names the node's store.</summary>
    public const string STORE_VARIABLE = "PROOF_COMPILED_STORE";

    /// <summary>The variable that names the replay profile's document, as it travels.</summary>
    public const string PROFILE_VARIABLE = "PROOF_COMPILED_PROFILE";

    /// <summary>The variable that names the folder of what the tests measured.</summary>
    public const string OUT_VARIABLE = "PROOF_COMPILED_OUT";

    private static readonly JsonSerializerOptions INDENTED = new() { WriteIndented = true };

    #endregion

    #region Fields

    private readonly ProofProfileFolder m_folder = new();

    #endregion

    #region Constructors

    private ProofCompiledRig(string store, string data, string output)
    {
        Data = data;
        Out = output;
        Directory.CreateDirectory(output);
        Blobs = new ProofTestBlobService(m_folder.In("blobs"));
        var machine = ProofDegreeMachine.Current();
        var admits = ProofDegree.Of(machine).Degree > 0;
        if (!admits)
            TestContext.Out.WriteLine($"this machine ({machine.TotalMemory >> 30} GiB) is below what a node's admission takes a process of a library on: one process at a time is admitted");

        Node = new ProofNode(new ProofProfileRootFixed(store), new ProofNodeSettings
        {
            Admission = admits ? null : new ProofDegreeFake(ProofDegreeFake.Mac(cores: machine.Cores, total: 16, available: 15)).Admission()
        });
    }

    #endregion

    #region Functions

    /// <summary>The rig of the workflow's node; ignores the test on a developer's machine, where there is none.</summary>
    /// <param name="needsData">Whether the test needs the projects.</param>
    /// <returns>The rig.</returns>
    public static ProofCompiledRig Require(bool needsData = true)
    {
        var store = Environment.GetEnvironmentVariable(STORE_VARIABLE);
        var data = Environment.GetEnvironmentVariable(DATA_VARIABLE);
        var output = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        if (string.IsNullOrEmpty(store) || string.IsNullOrEmpty(output) || (needsData && string.IsNullOrEmpty(data)))
        {
            var message = $"The compiled form runs on the build server alone ({STORE_VARIABLE}, {DATA_VARIABLE}, {OUT_VARIABLE}).";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        return new ProofCompiledRig(store!, data ?? "", output!);
    }

    /// <summary>The replay profile's document the workflow settled, put into the blob store; null when the workflow names none.</summary>
    /// <returns>The document's reference.</returns>
    public async Task<ProofProfileRefData?> ProfileAsync()
    {
        var path = Environment.GetEnvironmentVariable(PROFILE_VARIABLE);
        if (string.IsNullOrEmpty(path))
            return null;

        var profile = MemoryPackSerializer.Deserialize<ProofProfileData>(await File.ReadAllBytesAsync(path))!;
        return new ProofProfileRefData
        {
            Id = profile.Id, ManifestSha256 = profile.Environment.ManifestSha256, BlobId = await Blobs.UploadFileAsync(path), Sha256 = ProofPackageCodec.HashFile(path),
            Bytes = new FileInfo(path).Length
        };
    }

    /// <summary>A copy of a project.</summary>
    /// <param name="name">The project.</param>
    /// <param name="variant">The copy.</param>
    /// <returns>The copy.</returns>
    public ProofCompiledKit Kit(string name, string variant = ProofCompiledKit.HONEST)
    {
        return ProofCompiledKit.Of(Data, name, variant);
    }

    /// <summary>
    /// Makes the node ready for a project's compiled form and says what it took: the revision's replay profile taken by
    /// its document, as <c>Proof.PrepareProfile</c> takes it, or the check profile's parts and the statement check.
    /// </summary>
    /// <param name="profile">The replay profile's document; null: the check profile's revision.</param>
    /// <returns>What the preparation took.</returns>
    public async Task<ProofPreparationData> PrepareAsync(ProofProfileRefData? profile)
    {
        if (profile != null)
            return await ProofNodePreparation.RunAsync(Node, profile, Blobs, null, Log, CancellationToken.None);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        using var answer = await Node.PrepareAsync(null, null, Log, CancellationToken.None);
        return new ProofPreparationData
        {
            ProfileId = "check", Prepared = answer.IsReady ? ProofPreparationData.PROFILE : ProofResultWords.NONE, FaultMessage = answer.IsReady ? "" : answer.Fault.ToString(),
            Seconds = watch.Elapsed.TotalSeconds, FetchedBytes = answer.Report.FetchedBytes, Steps = [.. answer.Report.Steps.Select(ProofNodePreparation.Step)]
        };
    }

    /// <summary>
    /// What the node puts around the programs here, as its probe found it, written into the log with what the probes
    /// said, and held to what the workflow set the runner up with.
    /// </summary>
    /// <returns>The sandbox word every answer must state: on Linux the probe's, elsewhere <c>none</c>.</returns>
    public string Sandbox()
    {
        if (!OperatingSystem.IsLinux())
            return ProofResultWords.NONE;

        var means = Node.Means();
        TestContext.Out.WriteLine($"sandbox {means.Sandbox}, scope {means.Scope}: {means.Problem()}; the probes said: {string.Join(" | ", ProofReplayProbe.LastSaid())}");
        Assert.Multiple(() =>
        {
            if (Environment.GetEnvironmentVariable(SANDBOX_VARIABLE) is { Length: > 0 } sandbox)
                Assert.That(means.Sandbox, Is.EqualTo(sandbox), "the sandbox the runner was set up with");

            if (Environment.GetEnvironmentVariable(SCOPE_VARIABLE) is { Length: > 0 } scope)
                Assert.That(means.Scope, Is.EqualTo(scope == "scope"), "the scope the runner was set up with");
        });
        return means.Sandbox;
    }

    /// <summary>The pinned toolchain's <c>lake comparator</c> on two exports, with the configuration the statement check has.</summary>
    /// <param name="kit">The project: its theorems, its challenge's record.</param>
    /// <param name="solution">The solution's export.</param>
    /// <param name="challenge">The challenge's export, unpacked.</param>
    /// <param name="folder">The folder it works in.</param>
    /// <returns>How the comparator ended.</returns>
    public (string Execution, string Outcome, string Message) Comparator(ProofCompiledKit kit, ProofConfirmExport solution, string challenge, string folder)
    {
        using var pinned = Node.PrepareAsync(ProofProfileUse.Confirm, null, Log, CancellationToken.None).GetAwaiter().GetResult();
        var request = new ProofConfirmRequest
        {
            Folder = Path.Combine(folder, "comparator"), Theorem = kit.Theorems[0], ChallengeKey = "", ChallengeExportKey = "", Solution = solution,
            Challenge = new ProofConfirmExport { Path = challenge, Sha256 = kit.ChallengeSha256, Bytes = kit.ChallengeBytes }, WallCap = TimeSpan.FromHours(1)
        };
        var configuration = ProofStatementCheckRun.Configuration(new ProofStatementCheckRequest
        {
            Folder = request.Folder, Theorems = kit.Theorems, Solution = solution.Path, SolutionBytes = solution.Bytes, Challenge = challenge, ChallengeBytes = kit.ChallengeBytes,
            WallCap = TimeSpan.FromHours(1)
        });
        var (process, output) = ProofConfirmRun.Judge(pinned.Setup!, request, configuration);
        return ProofConfirmEndings.Classify(process, output.Lines, output.Unreadable);
    }

    /// <summary>Runs <c>Proof.ExportCompiled</c> on a package, as the node's activity does.</summary>
    /// <param name="package">The package.</param>
    /// <returns>The answer.</returns>
    public Task<ProofCompiledExportData> ExportAsync(ProofCompiledPackageData package)
    {
        var folder = m_folder.In("work-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        return new ProofCompiledTaskExport(Node, Blobs, Log).RunAsync(package, folder, null, CancellationToken.None);
    }

    /// <summary>Runs <c>Proof.ReplayModules</c> on a package, as the node's activity does.</summary>
    /// <param name="package">The package.</param>
    /// <returns>The answer.</returns>
    public Task<ProofReplayModulesData> ReplayAsync(ProofCompiledPackageData package)
    {
        var folder = m_folder.In("work-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        return new ProofCompiledTaskReplay(Node, Blobs, Log).RunAsync(package, folder, null, CancellationToken.None);
    }

    /// <summary>The rows of a replay's blob.</summary>
    /// <param name="answer">The replay's answer.</param>
    /// <returns>The rows.</returns>
    public List<ProofModuleRowData> Rows(ProofReplayModulesData answer)
    {
        return ProofPackageReader.Read<ProofModuleRowData>(Blobs.PathOf(answer.RowsBlobId), ProofPackageKind.ModuleRows, answer.Modules, ProofPackageCodec.MAX_ROW_FRAME_BYTES);
    }

    /// <summary>Writes what a test measured into the workflow's folder, as JSON, and into the test's log.</summary>
    /// <param name="name">The record's name.</param>
    /// <param name="record">The record.</param>
    public void Record(string name, object record)
    {
        var text = JsonSerializer.Serialize(record, INDENTED);
        File.WriteAllText(Path.Combine(Out, name + ".json"), text);
        TestContext.Out.WriteLine($"== {name}\n{text}");
    }

    /// <summary>Removes the test's own folder.</summary>
    public void Dispose()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Properties

    /// <summary>The node.</summary>
    public ProofNode Node { get; }

    /// <summary>The blob store.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>The log of the node's tasks.</summary>
    public ProofTestLogger Log { get; } = new();

    /// <summary>The folder of the projects.</summary>
    public string Data { get; }

    /// <summary>A folder of the test's own, removed with the rig.</summary>
    public string Work => m_folder.Path;

    /// <summary>The folder of what the tests measured.</summary>
    public string Out { get; }

    #endregion
}
