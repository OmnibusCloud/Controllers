using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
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

    #endregion

    #region Constructors

    /// <summary>Starts an engine and its machines.</summary>
    /// <param name="machines">How many.</param>
    /// <param name="linked">Whether the machines stand behind a link, with a blob store of their own (<see cref="ProofTestBlobLink"/>).</param>
    public ProofRunHost(int machines = 3, bool linked = false)
    {
        Machine = new ProofNodeRig();
        ProofNode.Give(Machine.Settings);
        Engine = new ProofEngineRig(Machine.Root, machines, linked);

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
        return await Engine.ScriptAsync(SCRIPT, await SetAsync(lines), options ?? new ProofCheckOptionsData());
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

        var run = ProofSettledRun.Of(variables, Engine.Blobs);
        NamesNoMachine(run);
        return run;
    }

    /// <summary>
    /// Starts the script, has every program of one fan-out run until it is ended, and cancels the job once one does:
    /// on the host and on the machines, as a server does.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="patience">How long anything may take.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public async Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> CancelAsync(int items, ProofFanOut fanOut, TimeSpan patience)
    {
        var set = await SetAsync(ProofRunDrive.Lines(items));
        var job = Engine.Engine.Compile(Engine.ScriptOf(SCRIPT));
        var task = Engine.Engine.ScheduleProcessing(job);
        var ended = new TaskCompletionSource<IWitProcessingStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        task.ProcessingFinished += (_, _) => ended.SetResult(task.Status!);
        Engine.Nodes.Asked = asked =>
        {
            if (Machine.Lean.Hold || asked - FirstFanOut != fanOut.Place)
                return;

            while (Machine.Lean.Started.Wait(0))
            {
            }

            Machine.Lean.Hold = true;
        };

        task.Run(set, new ProofCheckOptionsData());
        Assert.That(SpinWait.SpinUntil(() => Machine.Lean.Hold || ended.Task.IsCompleted, patience), Is.True);
        Assert.That(await Machine.Lean.Started.WaitAsync(patience), Is.True, "a program of the fan-out runs");

        task.Cancel();
        Engine.Cancel();
        var status = await ended.Task.WaitAsync(patience);
        Engine.AssertKept(job.Variables);
        return (status, job.Variables);
    }

    /// <summary>
    /// Has the programs of every machine tell the truth of a set of <see cref="ProofRunDrive.Lines"/>: the items of
    /// <see cref="IsFalse"/> are rejected, and a comparator confirms an export when it is a true item's and the
    /// challenge's it is held to is that item's, and no other.
    /// </summary>
    /// <param name="attempts">How many items stand one after another at one challenge.</param>
    public void TellTheTruth(int attempts = 1)
    {
        Machine.Lean.Judge = index => IsFalse(index) ? ProofNodeLeanFake.Result(ProofCheckVerdict.Rejected, error: "linarith failed") : null;
        Machine.Lean.Confirmation = request =>
        {
            var solution = Exported(request.Solution.Path, "item ");
            var challenge = Exported(request.Challenge.Path, "challenge t");
            var holds = solution >= 0 && !IsFalse(solution) && solution / attempts == challenge;
            return ProofNodeLeanFake.Confirmed(request, holds ? ProofResultWords.ACCEPTED : ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.COMPLETED);
        };
    }

    /// <summary>Whether an item of a set is no proof.</summary>
    /// <param name="index">The item.</param>
    /// <returns>True for every seventh, from the second on.</returns>
    public static bool IsFalse(int index)
    {
        return index % 7 == 1;
    }

    /// <summary>The rows that say something else than the truth, or less than that all of it is settled.</summary>
    /// <param name="run">The documents.</param>
    /// <returns>Each with what it says; none for a run that says it all.</returns>
    public static IReadOnlyList<string> Untrue(ProofSettledRun run)
    {
        return
        [
            .. Enumerable.Range(0, run.Rows.Count)
                .Where(index => IsFalse(index)
                    ? !run.Row(index).StartsWith("ok rejected ", StringComparison.Ordinal) || !run.Row(index).EndsWith(" none none complete", StringComparison.Ordinal)
                    : !run.Row(index).StartsWith("ok accepted ", StringComparison.Ordinal) || !run.Row(index).EndsWith(" confirmed verified complete", StringComparison.Ordinal))
                .Select(index => $"{index}: {run.Row(index)}")
        ];
    }

    /// <summary>The fan-out a node's work is of.</summary>
    /// <param name="work">The work.</param>
    /// <returns>The fan-out.</returns>
    public ProofFanOut FanOutOf(ProofTestNodeWork work)
    {
        return ProofFanOut.ALL[work.FanOut - FirstFanOut];
    }

    /// <summary>Loses the first answer that comes back in each of some fan-outs: the machine did its work, and nothing of it arrives.</summary>
    /// <param name="fanOuts">The fan-outs.</param>
    public void Lose(IEnumerable<ProofFanOut> fanOuts)
    {
        var left = new ConcurrentDictionary<ProofFanOut, bool>(fanOuts.Select(fanOut => KeyValuePair.Create(fanOut, true)));
        Engine.Nodes.Returned = work => Task.FromResult(left.TryRemove(FanOutOf(work), out _) ? null : work.Result);
    }

    /// <summary>Makes what a node returned anew, its rows as the test changes them.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="work">The node's work.</param>
    /// <param name="kind">What the blob's rows are.</param>
    /// <param name="change">Told of every row.</param>
    /// <returns>The reference to the changed rows: well formed, its digest, its size and the exports it names their own.</returns>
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
        forged.ExportBlobIds = ProofRunRows.Exports(rows);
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
        var texts = ProofRunDocuments.ALL.Select(run.Text).ToList();
        Engine.AssertNoLeak(texts);
        var nodes = Engine.Nodes.CompatibleNodes.SelectMany(node => new[] { node.NodeId.ToString("D"), node.NodeId.ToString("N") }).ToList();
        Assert.That(texts.SelectMany(text => nodes.Where(node => text.Contains(node, StringComparison.OrdinalIgnoreCase))), Is.Empty);
    }

    /// <summary>What an export of the stand-in is of: the number behind its opening; -1 for another export.</summary>
    private static int Exported(string path, string opening)
    {
        var line = File.ReadLines(path).First();
        var at = line.IndexOf("of " + opening, StringComparison.Ordinal);
        return at >= 0 && int.TryParse(line[(at + 3 + opening.Length)..].TrimEnd('"', '}'), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
    }

    private Task<Guid> SetAsync(IEnumerable<string> lines)
    {
        FirstFanOut = Engine.Nodes.FanOuts + 1;
        return Engine.Blobs.UploadBytesAsync(Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n"))), "items.jsonl");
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
