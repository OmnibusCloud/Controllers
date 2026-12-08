using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// A node of the build server for the full stage: the store the workflow prepared (the pinned
/// toolchain and the controller's <c>which</c>, no library), the machine as it is (its figures, its
/// sandbox and scope as its probes find them), a blob store of files, and the folder the kits' exports
/// were put in. A copy runs as on a client: package in, result out. What each copy cost is written to
/// the log and to the records the workflow keeps.
/// </summary>
internal sealed class ProofReplayRealNode
{
    #region Constants

    /// <summary>Every test of the full stage with Lean.</summary>
    public const string CATEGORY = "LeanReplay";

    /// <summary>The kits through both verifications, honest and doctored: on every platform.</summary>
    public const string KITS = "LeanReplayKits";

    /// <summary>Caps far below a kit's need: on every platform, and on Linux with and without the sandbox and the scope.</summary>
    public const string CAPS = "LeanReplayCaps";

    /// <summary>The second kernel's and the comparator's endings on a small export of core Lean: on every platform.</summary>
    public const string DRILLS = "LeanReplayDrills";

    /// <summary>The sandbox from inside: on Linux.</summary>
    public const string SANDBOX = "LeanReplaySandbox";

    /// <summary>The large formalization: by hand, on a 16 GB runner.</summary>
    public const string LARGE = "LeanReplayLarge";

    /// <summary>The folder of the store the workflow prepared.</summary>
    public const string STORE_VARIABLE = "PROOF_REPLAY_STORE";

    /// <summary>The folder the kits' exports were put in.</summary>
    public const string KITS_VARIABLE = "PROOF_REPLAY_KITS";

    /// <summary>A folder of the tests' own work.</summary>
    public const string WORK_VARIABLE = "PROOF_REPLAY_WORK";

    /// <summary>The folder the tests write their records to: measurements and endings.</summary>
    public const string RECORDS_VARIABLE = "PROOF_REPLAY_RECORDS";

    /// <summary>The sandbox word a copy must state on this runner; empty: not held to one.</summary>
    public const string SANDBOX_VARIABLE = "PROOF_REPLAY_SANDBOX";

    #endregion

    #region Fields

    private static readonly object RECORDS = new();
    private int m_jobs;

    #endregion

    #region Constructors

    private ProofReplayRealNode(string store, string kits, string work)
    {
        Store = store;
        Kits = kits;
        Work = work;
        Blobs = new ProofTestBlobService(Path.Combine(work, "blobs-" + Guid.NewGuid().ToString("N")[..8]));
        Node = new ProofNode(new ProofProfileRootFixed(store));
        Pins = ProofReplayPins.Read();
    }

    #endregion

    #region Functions

    /// <summary>The node the workflow prepared. Ignores the test on a developer's machine, where there is none; fails it on the build server.</summary>
    /// <returns>The node.</returns>
    public static ProofReplayRealNode Require()
    {
        var store = Environment.GetEnvironmentVariable(STORE_VARIABLE);
        var kits = Environment.GetEnvironmentVariable(KITS_VARIABLE) ?? "";
        var work = Environment.GetEnvironmentVariable(WORK_VARIABLE);
        if (string.IsNullOrEmpty(store) || string.IsNullOrEmpty(work))
        {
            var message = $"A node of the full stage is prepared on the build server alone ({STORE_VARIABLE}, {WORK_VARIABLE}).";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        Directory.CreateDirectory(work!);
        return new ProofReplayRealNode(store!, kits, work!);
    }

    /// <summary>The toolchain and the controller's <c>which</c>, as a verification runs with them.</summary>
    /// <returns>The setup.</returns>
    public async Task<ProofLeanSetup> SetupAsync()
    {
        using var profile = await Node.PrepareAsync(ProofProfileUse.Confirm, null, Log, CancellationToken.None);
        Assert.That(profile.Reason, Is.Empty, "the store holds the toolchain and the controller's which");
        return profile.Setup!;
    }

    /// <summary>A kit's export, as kits.sh put it.</summary>
    /// <param name="name">The kit's name in the file's (<c>pfr</c>, <c>carleson</c>, <c>grh</c>).</param>
    /// <param name="part">The part (<c>solution</c>, <c>challenge</c>, <c>wording</c>, <c>negative</c>).</param>
    /// <returns>The packed export's file.</returns>
    public string Kit(string name, string part)
    {
        var file = Path.Combine(Kits, $"{name}-{part}.ndjson.zst");
        Assert.That(File.Exists(file), Is.True, $"kits.sh put {Path.GetFileName(file)} where the tests look for it");
        return file;
    }

    /// <summary>
    /// Makes the package of a copy, as the host does: both exports as blobs (a packed export travels
    /// packed, a plain one plain), their records as the package names them, the caps given or by the rule.
    /// </summary>
    /// <param name="verification"><c>compare</c> or <c>kernel</c>.</param>
    /// <param name="export">The solution's export: packed (<c>.zst</c>) or plain.</param>
    /// <param name="challenge">The challenge's export, packed or plain.</param>
    /// <param name="kit">The kit whose Lean and theorems the package names.</param>
    /// <param name="theorems">The main theorems; null: the kit's.</param>
    /// <param name="axioms">The permitted axioms; null: the standard three.</param>
    /// <param name="caps">The caps; null: by the rule, from the exports' sizes.</param>
    /// <returns>The package.</returns>
    public async Task<ProofVerificationPackageData> PackageAsync(string verification, string export, string challenge, string kit, IReadOnlyList<string>? theorems = null,
        IReadOnlyList<string>? axioms = null, ProofCapsData? caps = null)
    {
        var (exportBytes, exportSha256) = ProofReplayDoctor.Measure(export);
        var (challengeBytes, challengeSha256) = ProofReplayDoctor.Measure(challenge);
        var packed = export.EndsWith(".zst", StringComparison.Ordinal);
        return new ProofVerificationPackageData
        {
            Verification = verification,
            Ticket = OutWit.Controller.AI.Proof.Delivery.ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            ExportBlobId = await Blobs.UploadFileAsync(export),
            ExportBlobSha256 = OutWit.Controller.AI.Proof.Delivery.ProofPackageCodec.HashFile(export),
            ExportBlobBytes = new FileInfo(export).Length,
            ExportCompression = packed ? ProofRunWords.ZSTD : ProofRunWords.NONE,
            ExportSha256 = exportSha256,
            ExportBytes = exportBytes,
            ChallengeExportBlobId = await Blobs.UploadFileAsync(challenge),
            ChallengeExportSha256 = challengeSha256,
            ChallengeExportBytes = challengeBytes,
            Lean = Pins.Of(kit, "LEAN"),
            LeanGithash = Pins.Of(kit, "LEAN_GITHASH"),
            Theorems = [.. theorems ?? Pins.Theorems(kit)],
            Caps = caps ?? ProofReplayCaps.Of(verification, exportBytes, challengeBytes),
            PermittedAxioms = [.. axioms ?? ProofAxioms.STANDARD]
        };
    }

    /// <summary>Runs a copy as a client does, and records what it cost.</summary>
    /// <param name="label">What the copy is, for the records.</param>
    /// <param name="package">The package.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The copy's result.</returns>
    public async Task<ProofVerificationResultData> RunAsync(string label, ProofVerificationPackageData package, CancellationToken token = default)
    {
        var folder = Path.Combine(Work, $"job-{Interlocked.Increment(ref m_jobs)}");
        Directory.CreateDirectory(folder);
        try
        {
            var result = await new ProofVerificationTask(Node, Blobs, Log).RunAsync(package.Verification, package, folder, new ProofReplayProgress(null), token);
            Record(label, package, result, Node.Means().Scope);
            return result;
        }
        finally
        {
            // A blob is a copy of an export of half a gigabyte: the runner's disk keeps only those at work.
            ProofNodeFolders.Remove(folder);
            foreach (var blob in new[] { package.ExportBlobId, package.ChallengeExportBlobId })
                ProofNodeFolders.RemoveFile(Blobs.PathOf(blob));
        }
    }

    /// <summary>Writes a line of the records: what a copy came to and what it cost against its caps.</summary>
    /// <param name="label">What the copy is.</param>
    /// <param name="package">Its package.</param>
    /// <param name="result">Its result.</param>
    /// <param name="scope">Whether the tree ran in a scope of the user's systemd.</param>
    public static void Record(string label, ProofVerificationPackageData package, ProofVerificationResultData result, bool scope)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"MEASURE {label} platform={ProofProfilePlatforms.Current} verification={package.Verification} execution={result.Execution} outcome={result.Outcome} "
            + $"precheck={result.Precheck?.Verdict ?? "-"} axioms={(result.Precheck?.AxiomsUsed is { } axioms ? string.Join(',', axioms) : "-")} refusal={(result.Refusal.Length > 0 ? result.Refusal : "-")} fault={(result.FaultCode.Length > 0 ? result.FaultCode : "-")} "
            + $"seconds={result.Seconds?.ToString("F1", CultureInfo.InvariantCulture) ?? "-"} peak={result.PeakBytes?.ToString(CultureInfo.InvariantCulture) ?? "-"} "
            + $"cap={package.Caps.MemoryBytes} wall={package.Caps.WallSeconds} sandbox={result.Sandbox} scope={(scope ? "yes" : "no")} exit={result.Ending?.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "-"} "
            + $"signal={result.Ending?.Signal?.ToString(CultureInfo.InvariantCulture) ?? "-"} message=\"{result.Ending?.Message ?? result.FaultMessage}\"");
        TestContext.Out.WriteLine(line);
        Keep("measures.txt", line + "\n");
    }

    /// <summary>Appends text to a file of the records, when the workflow keeps them.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="text">The text.</param>
    public static void Keep(string name, string text)
    {
        if (Environment.GetEnvironmentVariable(RECORDS_VARIABLE) is not { Length: > 0 } folder)
            return;

        lock (RECORDS)
        {
            var path = Path.Combine(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, text, new UTF8Encoding(false));
        }
    }

    /// <summary>The processes of the store's programs that run now: none must, once a copy has ended.</summary>
    /// <returns>Their names.</returns>
    public List<string> Running()
    {
        var running = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is { } file && Path.GetFullPath(file).StartsWith(Path.GetFullPath(Store), StringComparison.OrdinalIgnoreCase))
                        running.Add(process.ProcessName);
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // a process of the system's, or one that ended while it was asked
                }
            }
        }

        return running;
    }

    #endregion

    #region Properties

    /// <summary>The store's folder.</summary>
    public string Store { get; }

    /// <summary>The kits' folder.</summary>
    public string Kits { get; }

    /// <summary>The tests' own folder.</summary>
    public string Work { get; }

    /// <summary>The node.</summary>
    public ProofNode Node { get; }

    /// <summary>The host's blobs.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>The pins.</summary>
    public ProofReplayPins Pins { get; }

    /// <summary>The node's log.</summary>
    public ProofTestLogger Log { get; } = new();

    /// <summary>The sandbox word a copy must state here; empty: not held to one.</summary>
    public static string Sandbox => Environment.GetEnvironmentVariable(SANDBOX_VARIABLE) ?? "";

    #endregion
}
