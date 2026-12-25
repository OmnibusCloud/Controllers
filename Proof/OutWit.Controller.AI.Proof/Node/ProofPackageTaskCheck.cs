using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The items of a package checked: each sanitized and assembled here again, elaborated by Lean, its
/// verdict classified and its theorem compared with its challenge, and an accepted one's declaration
/// exported, for other machines to confirm.
/// <para>
/// A package with more than two items for each process goes through pooled processes, which import the
/// profile once; its accepted items run once more, alone, to write the module the exporter reads. A
/// smaller one runs each item in a fresh process, which writes it at once. Where no pooled process can
/// import the profile the pool's own rule runs the items fresh.
/// </para>
/// </summary>
internal sealed class ProofPackageTaskCheck : ProofPackageTask<ProofItemData>
{
    #region Constants

    /// <summary>How many items a pooled process must have for its import to be worth it.</summary>
    public const int POOL_ITEMS = 2;

    /// <summary>
    /// The memory cap of an item's process tree, the profile's own pages among it: 12 GiB, four above what
    /// the largest item of the golden set held.
    /// </summary>
    public const long MEMORY_CAP = 12L << 30;

    private static readonly string[] VERIFICATIONS = [ProofResultWords.CHECK, ProofResultWords.RECHECK];

    #endregion

    #region Constructors

    /// <summary>Makes the task.</summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofPackageTaskCheck(ProofNode node, IWitBlobService blobs, ILogger logger)
        : base(node, blobs, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override int IndexOf(ProofItemData entry)
    {
        return entry.Index;
    }

    /// <inheritdoc />
    protected override void EnsureEntries(IReadOnlyList<ProofItemData> entries, ProofCheckOptionsData options)
    {
        if (entries.Any(entry => entry.Id is null || entry.Challenge is null || entry.Solution is null || entry.Open is null || entry.Open.Any(line => line is null)))
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "an item of the package lacks a text");
    }

    /// <inheritdoc />
    protected override IEnumerable<ProofExportBlobData?> Work(ProofPackageRun<ProofItemData> run, string path, CancellationToken token)
    {
        var rows = new ProofCheckRowData[run.Entries.Count];
        var causes = new ProofCheckCause[run.Entries.Count];
        var items = run.Entries.Select(entry => ProofCheckItem.Of(entry, run.Options.MaxHeartbeats)).ToList();
        var runs = new List<int>();
        for (var index = 0; index < items.Count; index++)
        {
            if (items[index].Assembly != null)
            {
                runs.Add(index);
                continue;
            }

            // The host checks with the same code first; a node still does not run what it would not take.
            rows[index] = ProofCheckRows.Refused(items[index], run.Package.Ticket);
            run.Progress.Checked();
        }

        var policy = ProofConfirmPolicy.Of(run.Options.PermittedAxioms, run.Options.AllowNative).Set;
        if (run.Setup.Repl.Length > 0 && runs.Count > POOL_ITEMS * run.Degree)
            Pooled(run, items, runs, policy, rows, causes, token);
        else
            Fresh(run, items, runs, policy, rows, causes, token);

        token.ThrowIfCancellationRequested();
        ProofNodeFaults.EnsureWorked(runs.Select(index => causes[index]).ToList());
        ProofPackageWriter.Write(path, ProofPackageKind.Rows, rows);
        return rows.Select(row => row.Export);
    }

    #endregion

    #region Tools

    /// <summary>Every item in a fresh process that writes its module, and the accepted ones exported from it.</summary>
    private void Fresh(ProofPackageRun<ProofItemData> run, IReadOnlyList<ProofCheckItem> items, IReadOnlyList<int> runs, IReadOnlySet<string> policy, ProofCheckRowData[] rows,
        ProofCheckCause[] causes, CancellationToken token)
    {
        ProofNodePlaces.Run(runs.Count, Places(run), (at, ending) =>
        {
            var index = runs[at];
            var item = items[index].Lean(run.Folder, run.Options, policy, MEMORY_CAP);
            try
            {
                var result = Node.Lean.Check(run.Setup, item, ending);
                ending.ThrowIfCancellationRequested();
                run.Tally.Ran(result);
                causes[index] = result.Cause;
                var accepted = result.Verdict == ProofCheckVerdict.Accepted;
                run.Progress.Checked(accepted);
                var export = accepted ? Export(run, items[index], Node.Lean.Written(run.Setup, item, result, ending), ending) : null;
                rows[index] = ProofCheckRows.Of(items[index], run.Package.Ticket, result, ProofResultWords.FRESH, export, run.Options.MaxHeartbeats);
            }
            finally
            {
                ProofNodeFolders.Remove(item.Folder);
            }
        }, token);
    }

    /// <summary>The items through pooled processes, and then the accepted ones once more, for their exports.</summary>
    private void Pooled(ProofPackageRun<ProofItemData> run, IReadOnlyList<ProofCheckItem> items, IReadOnlyList<int> runs, IReadOnlySet<string> policy, ProofCheckRowData[] rows,
        ProofCheckCause[] causes, CancellationToken token)
    {
        var folder = Path.Combine(run.Folder, "pool");
        IReadOnlyList<ProofLeanItem> given = [.. runs.Select(index => items[index].Lean(run.Folder, run.Options, policy, 0))];
        var pool = Node.Lean.Pool(run.Setup, given, new ProofPoolOptions
        {
            Degree = run.Degree,
            Folder = folder,
            MemoryCap = MEMORY_CAP,
            Progress = new ProofPoolProgressNode(run.Progress)
        }, token);
        token.ThrowIfCancellationRequested();
        ProofNodeFolders.Remove(folder);

        // An item the pool ran in a fresh process has written its own.
        foreach (var item in given)
            ProofNodeFolders.Remove(item.Folder);

        var kills = pool.Rows.Count(row => row.Ending is ProofPoolEnding.TimedOut or ProofPoolEnding.MemoryCapped);
        run.Tally.Killed(kills);
        run.Tally.Died(pool.Rows.Count(row => row.Ending is ProofPoolEnding.Exited or ProofPoolEnding.Unreadable or ProofPoolEnding.Refused or ProofPoolEnding.Undetermined or ProofPoolEnding.NotSent));
        Logger.LogInformation("Proof: the pool: {Pool}; {Seconds:F0} s", pool.Stats.Describe(), pool.Seconds);

        var accepted = new List<(int Index, ProofPoolRow Row)>();
        foreach (var row in pool.Rows)
        {
            var index = runs[row.Index];
            causes[index] = row.Result.Cause;
            run.Tally.Ran(row.Result);
            if (row.Result.Verdict == ProofCheckVerdict.Accepted)
                accepted.Add((index, row));
            else
                rows[index] = ProofCheckRows.Of(items[index], run.Package.Ticket, row.Result, Word(row.Path), null, run.Options.MaxHeartbeats);
        }

        ProofNodePlaces.Run(accepted.Count, Places(run), (at, ending) =>
        {
            var (index, row) = accepted[at];
            var item = items[index].Lean(run.Folder, run.Options, policy, MEMORY_CAP);
            try
            {
                var export = Export(run, items[index], Node.Lean.Again(run.Setup, item, ending), ending);
                rows[index] = ProofCheckRows.Of(items[index], run.Package.Ticket, row.Result, Word(row.Path), export, run.Options.MaxHeartbeats);
            }
            finally
            {
                ProofNodeFolders.Remove(item.Folder);
            }
        }, token);
    }

    /// <summary>Sends an accepted item's export; an item without one keeps its verdict, and nobody can confirm it.</summary>
    private ProofExportBlobData? Export(ProofPackageRun<ProofItemData> run, ProofCheckItem item, ProofLeanExportResult export, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (export.Check != null)
            run.Tally.Ran(export.Check);

        run.Tally.Ran("", export.PeakMemory);
        var sent = export.IsExported ? Exports.Send(export, token) : null;
        if (sent == null)
            Logger.LogWarning("Proof: item {Index} was accepted and has no export: {Outcome}: {Reason}", item.Entry.Index, export.Outcome, Why(export));

        run.Progress.Exported();
        return sent;
    }

    private static string Why(ProofLeanExportResult export)
    {
        return export.Reason.Length > 0 ? export.Reason : export.Precheck is { IsAccepted: false } precheck ? precheck.Verdict : "";
    }

    private static string Word(ProofPoolPath path)
    {
        return path == ProofPoolPath.Pool ? ProofResultWords.POOL : ProofResultWords.FRESH;
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override IReadOnlyCollection<string> Verifications => VERIFICATIONS;

    /// <inheritdoc />
    protected override ProofPackageKind Entries => ProofPackageKind.Items;

    /// <inheritdoc />
    protected override ProofProfileUse Use => ProofProfileUse.Check;

    /// <inheritdoc />
    protected override long Share => 0;

    #endregion
}
