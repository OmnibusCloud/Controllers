using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A node without Lean: a folder of its own with the store in it, the small profile from a server on the
/// loopback address, stand-ins of the toolchain's programs, a machine whose figures a test sets, a blob
/// store of files and a log that is kept. Packages are made and their answers read as a host does.
/// </summary>
internal sealed class ProofNodeRig : IDisposable
{
    #region Constants

    /// <summary>What the server is asked for when a Lean release is to be described.</summary>
    public const string RELEASE = "release.json";

    #endregion

    #region Fields

    private static readonly ProofProfileSample SAMPLE = new(filler: 1 << 12);

    private static readonly ProofProfileGitSample GIT = new();

    /// <summary>What the rig's machine puts around a verification: no sandbox and no scope, with why.</summary>
    public static readonly ProofReplayMeans MEANS = new() { BwrapProblem = ProofReplayMeans.LINUX_ONLY, ScopeProblem = ProofReplayMeans.PROCESS_GROUP };

    private readonly ProofProfileFolder m_folder = new();
    private int m_works;

    #endregion

    #region Constructors

    /// <summary>Makes a node.</summary>
    /// <param name="machine">The machine's figures; null: one that holds four processes of the profile.</param>
    /// <param name="patience">How long a request for a share waits while none is out; null: a second.</param>
    /// <param name="portableGit">Whether a portable git is pinned for the machine's platform, as for Windows.</param>
    /// <param name="programs">Makes what runs on entries, from the node's admission; null: <see cref="Lean"/>.</param>
    public ProofNodeRig(ProofDegreeMachine? machine = null, TimeSpan? patience = null, bool portableGit = false,
        Func<ProofDegreeAdmission, IProofNodeLean>? programs = null)
    {
        Server = new ProofProfileServer();
        Machine = new ProofDegreeFake(machine ?? ProofDegreeFake.Linux(cores: 4, total: 64, available: 60));
        var admission = Machine.Admission(patience: patience ?? TimeSpan.FromSeconds(1));
        Tools = new ProofProfileToolsFake(SAMPLE);
        Lean = new ProofNodeLeanFake(admission);
        Blobs = new ProofTestBlobService(m_folder.In("blobs"));
        Settings = new ProofNodeSettings
        {
            Machine = Machine.Read,
            Admission = admission,
            Set = SAMPLE.Served(Server, portableGit ? GIT.Served(Server) : null),
            Programs = (_, _) => Programs(),
            Releases = Server.Address + RELEASE,
            Tools = Tools,
            Lean = programs?.Invoke(admission) ?? Lean,
            Free = _ => Free,
            Retries = [TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1)],
            Fetch = new ProofProfileFetchPolicy { Barren = 2, Delay = TimeSpan.FromMilliseconds(1), Stall = TimeSpan.FromSeconds(10) },
            Means = () => MEANS
        };
        Node = new ProofNode(new ProofProfileRootFixed(m_folder.In("store")), Settings);
        Log = new ProofTestLogger();
    }

    #endregion

    #region Functions

    /// <summary>Small items that the sanitizer accepts.</summary>
    /// <param name="count">How many.</param>
    /// <returns>The items, their indices from 0.</returns>
    public static List<ProofItemData> Items(int count)
    {
        return [.. Enumerable.Range(0, count).Select(index => new ProofItemData
        {
            Index = index,
            Id = $"item-{index}",
            Challenge = $"theorem t{index} : {index} + 1 = 1 + {index} := by sorry",
            Solution = "by norm_num"
        })];
    }

    /// <summary>Writes entries into a blob and makes the reference a host gives a node.</summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="kind">What the blob's entries are.</param>
    /// <param name="verification">What is asked.</param>
    /// <param name="entries">The entries.</param>
    /// <param name="index">An entry's index.</param>
    /// <returns>The reference.</returns>
    public Task<ProofBatchData> PackageAsync<T>(ProofPackageKind kind, string verification, IReadOnlyCollection<T> entries, Func<T, int> index) where T : class
    {
        return PackageAsync(Blobs, m_folder.Path, kind, verification, entries, index);
    }

    /// <summary>Makes a package as a host does, under the default options.</summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="folder">A folder for the file that is sent.</param>
    /// <param name="kind">What the blob's entries are.</param>
    /// <param name="verification">What is asked.</param>
    /// <param name="entries">The entries.</param>
    /// <param name="index">An entry's index.</param>
    /// <returns>The reference.</returns>
    public static Task<ProofBatchData> PackageAsync<T>(ProofTestBlobService blobs, string folder, ProofPackageKind kind, string verification, IReadOnlyCollection<T> entries, Func<T, int> index)
        where T : class
    {
        return ProofPackages.PublishAsync(blobs, folder, kind, verification, entries, index, ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData()));
    }

    /// <summary>A package of items to check.</summary>
    /// <param name="items">The items.</param>
    /// <returns>The reference.</returns>
    public Task<ProofBatchData> ItemsAsync(IReadOnlyCollection<ProofItemData> items)
    {
        return PackageAsync(ProofPackageKind.Items, ProofResultWords.CHECK, items, item => item.Index);
    }

    /// <summary>Checks a package.</summary>
    /// <param name="package">Its reference.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The reference of its rows, or the fault.</returns>
    public Task<ProofResultBatchData> CheckAsync(ProofBatchData package, CancellationToken token = default)
    {
        return RunAsync(new ProofPackageTaskCheck(Node, Blobs, Logger), ProofNodeWork.Check, package, token);
    }

    /// <summary>Exports a package of challenges.</summary>
    /// <param name="package">Its reference.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The reference of its rows, or the fault.</returns>
    public Task<ProofResultBatchData> ExportAsync(ProofBatchData package, CancellationToken token = default)
    {
        return RunAsync(new ProofPackageTaskChallenge(Node, Blobs, Logger), ProofNodeWork.Challenges, package, token);
    }

    /// <summary>Confirms a package.</summary>
    /// <param name="package">Its reference.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The reference of its rows, or the fault.</returns>
    public Task<ProofResultBatchData> ConfirmAsync(ProofBatchData package, CancellationToken token = default)
    {
        return RunAsync(new ProofPackageTaskConfirm(Node, Blobs, Logger), ProofNodeWork.Confirm, package, token);
    }

    /// <summary>Reads the rows of an answer, held to it as a host holds them.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="result">The answer.</param>
    /// <param name="kind">What the blob's rows are.</param>
    /// <returns>The rows.</returns>
    public List<T> Rows<T>(ProofResultBatchData result, ProofPackageKind kind) where T : class
    {
        return Rows<T>(Blobs, result, kind);
    }

    /// <summary>Reads the rows of an answer, held to it as a host holds them.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="result">The answer.</param>
    /// <param name="kind">What the blob's rows are.</param>
    /// <returns>The rows.</returns>
    public static List<T> Rows<T>(ProofTestBlobService blobs, ProofResultBatchData result, ProofPackageKind kind) where T : class
    {
        Assert.That(result.FaultCode, Is.Empty, result.FaultMessage);
        var path = blobs.PathOf(result.ResultsBlobId);
        Assert.Multiple(() =>
        {
            Assert.That(new FileInfo(path).Length, Is.EqualTo(result.SizeBytes));
            Assert.That(ProofPackageCodec.HashFile(path), Is.EqualTo(result.Sha256));
        });
        return ProofPackageReader.Read<T>(path, kind, result.ResultCount, ProofPackageCodec.MAX_ROW_FRAME_BYTES);
    }

    /// <summary>The text of an export that was sent.</summary>
    /// <param name="export">Its record.</param>
    /// <returns>The text.</returns>
    public string ExportText(ProofExportBlobData export)
    {
        var path = m_folder.In($"unpacked-{Interlocked.Increment(ref m_works)}.ndjson");
        new ProofExportDelivery(Blobs, Log).Fetch(export, path, CancellationToken.None);
        Assert.That(ProofPackageCodec.HashFile(path), Is.EqualTo(export.Sha256));
        return File.ReadAllText(path);
    }

    /// <summary>A folder of the rig's.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The path; the folder is not made.</returns>
    public string In(string name)
    {
        return m_folder.In(name);
    }

    private async Task<ProofResultBatchData> RunAsync<TEntry>(ProofPackageTask<TEntry> task, ProofNodeWork work, ProofBatchData package, CancellationToken token) where TEntry : class
    {
        var folder = m_folder.In($"work-{Interlocked.Increment(ref m_works)}");
        Directory.CreateDirectory(folder);
        var progress = ProofNodeProgress.Enter(Guid.NewGuid(), work, package.EntryCount, (fraction, stage) => Reports.Enqueue((fraction, stage)), Logger);
        try
        {
            return await task.RunAsync(package, folder, progress, token);
        }
        finally
        {
            progress.Leave(0);
            Left = [.. Directory.GetFileSystemEntries(folder).Select(entry => Path.GetFileName(entry)!)];
        }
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

    /// <summary>Finds the machine's own git and curl: both are there.</summary>
    public Func<ProofProfilePrograms> Programs { get; set; } = () => new ProofProfilePrograms { Git = "git", Curl = "curl" };

    /// <summary>The programs that make a profile.</summary>
    public ProofProfileToolsFake Tools { get; }

    /// <summary>The programs that run on entries.</summary>
    public ProofNodeLeanFake Lean { get; }

    /// <summary>Where the profile is fetched from.</summary>
    public ProofProfileServer Server { get; }

    /// <summary>The blobs.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>The node's log.</summary>
    public ProofTestLogger Log { get; }

    /// <summary>The log as the adapters hand it on.</summary>
    public ILogger Logger => ProofLoggerGuarded.Wrap(Log);

    /// <summary>Every report of progress, in order.</summary>
    public ConcurrentQueue<(double Fraction, string Stage)> Reports { get; } = new();

    /// <summary>What the last package left in its folder.</summary>
    public IReadOnlyList<string> Left { get; private set; } = [];

    /// <summary>The folder everything of the rig lies in: what no row, line or answer may name.</summary>
    public string Root => m_folder.Path;

    #endregion
}
