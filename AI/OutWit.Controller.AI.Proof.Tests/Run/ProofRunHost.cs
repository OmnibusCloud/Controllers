using System.Collections;
using System.Text;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// <c>ProofRun</c> end to end in one process: the module as the engine's own loader loads it, the real Grid, nodes of
/// their own ids that do the work of a node but for Lean (<see cref="ProofNodeLeanFake"/>), and the script of the
/// controller's folder. What comes out is read as a lab reads it: by the job's variables and the documents' blobs.
/// </summary>
internal sealed class ProofRunHost : IDisposable
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "ProofRun";

    private static readonly string[] DOCUMENTS = [.. ProofRunDocuments.ALL];

    #endregion

    #region Constructors

    /// <summary>Starts an engine and its machines.</summary>
    /// <param name="machines">How many.</param>
    public ProofRunHost(int machines = 3)
    {
        Machine = new ProofNodeRig();
        ProofNode.Give(Machine.Settings);
        Engine = new ProofEngineRig(Machine.Root, machines);

        // A run numbers its challenges anew: what a test says of the items is not said of them.
        Machine.Lean.Challenged = _ => null;
    }

    #endregion

    #region Functions

    /// <summary>Runs the script over a set whose items have a challenge each, named <c>t0</c>, <c>t1</c> and so on.</summary>
    /// <param name="items">How many.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> StartAsync(int items, ProofCheckOptionsData? options = null)
    {
        return StartAsync(ProofRunDrive.Lines(items), options);
    }

    /// <summary>Runs the script over a set.</summary>
    /// <param name="lines">The set's lines.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public async Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> StartAsync(IEnumerable<string> lines, ProofCheckOptionsData? options = null)
    {
        var items = await Engine.Blobs.UploadBytesAsync(Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))), "items.jsonl");
        FirstFanOut = Engine.Nodes.FanOuts + 1;
        return await Engine.ScriptAsync(SCRIPT, items, options ?? new ProofCheckOptionsData());
    }

    /// <summary>Runs the script to its end and reads its documents.</summary>
    /// <param name="items">The items.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>The documents, held to their schemas and to each other.</returns>
    public Task<ProofSettledRun> RunAsync(int items, ProofCheckOptionsData? options = null)
    {
        return RunAsync(ProofRunDrive.Lines(items), options);
    }

    /// <summary>Runs the script to its end and reads its documents.</summary>
    /// <param name="lines">The set's lines.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>The documents, held to their schemas and to each other.</returns>
    public async Task<ProofSettledRun> RunAsync(IEnumerable<string> lines, ProofCheckOptionsData? options = null)
    {
        var (status, variables) = await StartAsync(lines, options);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        Assert.That((IEnumerable)variables["returned"].Value!, Is.Empty, "what the machines returned is not left in the job");

        var run = ProofSettledRun.Of(DOCUMENTS.ToDictionary(word => word, word => File.ReadAllBytes(Engine.Blobs.PathOf((Guid)variables[word].Value!))));
        NamesNoMachine(run);
        return run;
    }

    /// <summary>The fan-out a node's work is of.</summary>
    /// <param name="work">The work.</param>
    /// <returns>The fan-out.</returns>
    public ProofFanOut FanOutOf(ProofTestNodeWork work)
    {
        return ProofFanOut.ALL[work.FanOut - FirstFanOut];
    }

    /// <summary>Makes what a node returned anew, its rows as the test changes them.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="work">The node's work.</param>
    /// <param name="kind">What the blob's rows are.</param>
    /// <param name="change">Told of every row.</param>
    /// <returns>The reference to the changed rows: well formed, its digest and its size their own.</returns>
    public async Task<ProofResultBatchData> ForgeAsync<T>(ProofTestNodeWork work, ProofPackageKind kind, Action<T> change) where T : class
    {
        var rows = ProofNodeRig.Rows<T>(Engine.Blobs, work.Result, kind);
        rows.ForEach(change);
        return await AnswerAsync(work, kind, rows);
    }

    /// <summary>Makes an answer to a node's package of rows of the test's own.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="work">The node's work.</param>
    /// <param name="kind">What the blob's rows are.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The reference.</returns>
    public async Task<ProofResultBatchData> AnswerAsync<T>(ProofTestNodeWork work, ProofPackageKind kind, IReadOnlyCollection<T> rows) where T : class
    {
        var path = Machine.In($"{Guid.NewGuid():N}.forged");
        ProofPackageWriter.Write(path, kind, rows);
        var forged = work.Result.Clone();
        forged.ResultCount = rows.Count;
        forged.SizeBytes = new FileInfo(path).Length;
        forged.Sha256 = ProofPackageCodec.HashFile(path);
        forged.ResultsBlobId = await Engine.Blobs.UploadFileAsync(path);
        return forged;
    }

    /// <summary>The entries of a package as the server sent them.</summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="package">The package.</param>
    /// <param name="kind">What it holds.</param>
    /// <returns>The entries.</returns>
    public List<T> Entries<T>(ProofBatchData package, ProofPackageKind kind) where T : class
    {
        return ProofPackageReader.Read<T>(Engine.Blobs.PathOf(package.EntriesBlobId), kind, package.EntryCount, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);
    }

    /// <summary>Holds the documents and everything that was logged to naming no machine, no folder, no ticket and no blob.</summary>
    /// <param name="run">The documents.</param>
    public void NamesNoMachine(ProofSettledRun run)
    {
        var texts = DOCUMENTS.Select(run.Text).ToList();
        Engine.AssertNoLeak(texts);
        var nodes = Engine.Nodes.CompatibleNodes.SelectMany(node => new[] { node.NodeId.ToString("D"), node.NodeId.ToString("N") }).ToList();
        Assert.That(texts.SelectMany(text => nodes.Where(node => text.Contains(node, StringComparison.OrdinalIgnoreCase))), Is.Empty);
    }

    #endregion

    #region IDisposable

    /// <summary>Ends the machines and removes everything they left.</summary>
    public void Dispose()
    {
        Engine.Dispose();
        Machine.Dispose();
    }

    #endregion

    #region Properties

    /// <summary>The machine every in-process node runs on: what its programs say is the test's.</summary>
    public ProofNodeRig Machine { get; }

    /// <summary>The engine, its blobs and its nodes.</summary>
    public ProofEngineRig Engine { get; }

    /// <summary>The number of the last run's first fan-out among those the engine started.</summary>
    private int FirstFanOut { get; set; } = 1;

    #endregion
}
