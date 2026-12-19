using System.Collections.Concurrent;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// A node of the full stage without Lean: the small profile's toolchain from a server on the loopback
/// address, a machine whose figures a test sets, a blob store of files, no sandbox and no scope, and the
/// stand-in of both programs (<c>Confirm/fake_comparator.py</c>, run by the machine's Python in lake's and
/// in nanoda's place), told what to print by a file of orders in the job's folder.
/// </summary>
internal sealed class ProofReplayRig : IDisposable
{
    #region Constants

    /// <summary>Why the rig's node has no sandbox.</summary>
    public const string NO_SANDBOX = "the rig has no sandbox";

    /// <summary>Why the rig's node has no scope.</summary>
    public const string NO_SCOPE = "the rig has no scope";

    private const string SCRIPT = "fake_comparator.py";
    private const string ORDERS = "fake_comparator.json";

    private static readonly ProofProfileSample SAMPLE = new(filler: 1 << 12);

    #endregion

    #region Fields

    private readonly ProofProfileFolder m_folder = new();
    private int m_jobs;

    #endregion

    #region Constructors

    /// <summary>Makes a node. Ignores the calling test when the machine has no Python (fails it on the build server).</summary>
    /// <param name="machine">The machine's figures; null: a roomy Linux machine.</param>
    public ProofReplayRig(ProofDegreeMachine? machine = null)
    {
        var python = ProofPoolFake.Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of a verification run the stand-in of its programs with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        Server = new ProofProfileServer();
        Machine = new ProofDegreeFake(machine ?? ProofDegreeFake.Linux(cores: 4, total: 64, available: 60));
        var admission = Machine.Admission(patience: TimeSpan.FromSeconds(1));
        Blobs = new ProofTestBlobService(m_folder.In("blobs"));
        IReadOnlyList<string> stand = [python!, "-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Confirm", SCRIPT)];
        Settings = new ProofNodeSettings
        {
            Machine = Machine.Read,
            Admission = admission,
            Set = SAMPLE.Served(Server),
            Tools = new ProofProfileToolsFake(SAMPLE),
            Lean = new ProofNodeLeanFake(admission),
            Free = _ => Free,
            Retries = [TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1)],
            Fetch = new ProofProfileFetchPolicy { Barren = 2, Delay = TimeSpan.FromMilliseconds(1), Stall = TimeSpan.FromSeconds(10) },
            Means = () => new ProofReplayMeans { BwrapProblem = NO_SANDBOX, ScopeProblem = NO_SCOPE },
            ComparatorProgram = stand,
            KernelProgram = stand
        };
        Node = new ProofNode(new ProofProfileRootFixed(m_folder.In("store")), Settings);
    }

    #endregion

    #region Functions

    /// <summary>Uploads the blobs of an export and a challenge's export and makes their package.</summary>
    /// <param name="verification"><c>compare</c> or <c>kernel</c>.</param>
    /// <param name="export">The export, decompressed.</param>
    /// <param name="packed">Whether the export travels packed.</param>
    /// <returns>The package.</returns>
    public async Task<ProofVerificationPackageData> PackageAsync(string verification, byte[]? export = null, bool packed = true)
    {
        export ??= ProofReplayPackages.Export();
        var challenge = ProofReplayPackages.Challenge();
        var blob = packed ? ProofReplayPackages.Pack(export) : export;
        var exportId = await Blobs.UploadBytesAsync(blob, "export");
        var challengeId = await Blobs.UploadBytesAsync(ProofReplayPackages.Pack(challenge), "challenge");
        return ProofReplayPackages.Package(verification, export, blob, exportId, challenge, challengeId);
    }

    /// <summary>
    /// Runs a copy, the stand-in told what to print.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="stdout">What the stand-in writes on its standard output.</param>
    /// <param name="stderr">What it writes on its standard error.</param>
    /// <param name="exit">Its exit code.</param>
    /// <param name="sleep">How long it sleeps first, in seconds.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The copy's result.</returns>
    public async Task<ProofVerificationResultData> RunAsync(ProofVerificationPackageData package, IReadOnlyList<string>? stdout = null, string stderr = "", int exit = 0,
        double sleep = 0, CancellationToken token = default)
    {
        Job = m_folder.In($"job-{Interlocked.Increment(ref m_jobs)}");
        Directory.CreateDirectory(Job);
        File.WriteAllText(Path.Combine(Job, ORDERS), JsonSerializer.Serialize(new { stdout = stdout ?? [], stderr, exit, sleep }));
        Reports.Clear();
        var progress = new ProofReplayProgress((fraction, words) => Reports.Enqueue((fraction, words)));
        return await new ProofVerificationTask(Node, Blobs, Log).RunAsync(package.Verification, package, Job, progress, token);
    }

    /// <summary>A file the stand-in wrote in the job's folder, as JSON; null when it did not run.</summary>
    /// <param name="name">The file's name.</param>
    /// <returns>The document.</returns>
    public JsonDocument? Written(string name)
    {
        var path = Path.Combine(Job, name);
        return File.Exists(path) ? JsonDocument.Parse(File.ReadAllText(path)) : null;
    }

    #endregion

    #region IDisposable

    /// <summary>Ends the server and removes the folder.</summary>
    public void Dispose()
    {
        Server.Dispose();
        m_folder.Dispose();
    }

    #endregion

    #region Properties

    /// <summary>The node.</summary>
    public ProofNode Node { get; }

    /// <summary>What stands in for the machine on it.</summary>
    public ProofNodeSettings Settings { get; }

    /// <summary>The machine.</summary>
    public ProofDegreeFake Machine { get; }

    /// <summary>The free bytes of its disk.</summary>
    public long Free { get; set; } = 1L << 40;

    /// <summary>The host's blobs.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>The server of the profile.</summary>
    public ProofProfileServer Server { get; }

    /// <summary>The node's log.</summary>
    public ProofTestLogger Log { get; } = new();

    /// <summary>The last copy's folder.</summary>
    public string Job { get; private set; } = "";

    /// <summary>What the machine's user saw of the last copy.</summary>
    public ConcurrentQueue<(double Fraction, string Words)> Reports { get; } = new();

    #endregion
}
