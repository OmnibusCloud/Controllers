using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// One package of a job on a node, from its reference to the reference of its rows. In this order, so
/// that nothing is fetched in vain: the reference is held to the rules; the machine is asked whether it
/// can hold a process of the work at all; the package's blob is fetched, held to its reference and read;
/// then, in the package's turn, the profile is made ready (or found held), the entries are worked on, and
/// the rows go back as a blob. A package the node does not work on comes back with the code and the fixed
/// words of why, and no blob; a cancelled one gives nothing.
/// </summary>
/// <typeparam name="TEntry">What an entry of the package is.</typeparam>
internal abstract class ProofPackageTask<TEntry> where TEntry : class
{
    #region Constants

    /// <summary>The free disk a package's work needs beside the profile: the exports in the making, tens of megabytes each, a gigabyte at the most.</summary>
    public const long LEAST_DISK = 2L << 30;

    /// <summary>The file the rows are written to, in the package's folder.</summary>
    public const string ROWS_FILE = "rows.bin";

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the task.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    protected ProofPackageTask(ProofNode node, IWitBlobService blobs, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(blobs);
        ArgumentNullException.ThrowIfNull(logger);

        Node = node;
        Blobs = blobs;
        Logger = logger;
        Exports = new ProofExportDelivery(blobs, logger, node.Retries);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Works on a package.
    /// </summary>
    /// <param name="package">The package's reference.</param>
    /// <param name="folder">A folder of its own, which the caller removes.</param>
    /// <param name="progress">The share's picture, which the package was entered in.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The reference of its rows, or why the node does not work on it.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled; nothing of the package runs any more.</exception>
    public async Task<ProofResultBatchData> RunAsync(ProofBatchData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        try
        {
            return await WorkAsync(package, folder, progress, token).ConfigureAwait(false);
        }
        catch (ProofPackageException refused)
        {
            token.ThrowIfCancellationRequested();
            return Fault(package, refused);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) && ProofProfileException.Files("", exception).Fault == ProofProfileFault.Disk)
        {
            Logger.LogError(exception, "Proof: the disk is full");
            return Fault(package, ProofNodeFaults.Disk());
        }
    }

    /// <summary>An entry's index.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The index.</returns>
    protected abstract int IndexOf(TEntry entry);

    /// <summary>
    /// Holds the entries to what the activity can be given, before anything is made ready for them.
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <param name="options">The run's options.</param>
    /// <exception cref="ProofPackageException">They are not entries of such a package.</exception>
    protected abstract void EnsureEntries(IReadOnlyList<TEntry> entries, ProofCheckOptionsData options);

    /// <summary>
    /// Works on the entries and writes their rows as a package.
    /// </summary>
    /// <param name="run">The package.</param>
    /// <param name="path">The file the rows are written to.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The exports the rows name, a record or none for each row: the answer's reference names their blobs.</returns>
    /// <exception cref="ProofPackageException">No entry could be worked on, for a reason of the machine's.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled; no process runs any more.</exception>
    protected abstract IEnumerable<ProofExportBlobData?> Work(ProofPackageRun<TEntry> run, string path, CancellationToken token);

    /// <summary>How many places work on the entries at once: the degree, and one that fetches or sends beside them.</summary>
    /// <param name="run">The package.</param>
    /// <returns>The places.</returns>
    protected static int Places(ProofPackageRun<TEntry> run)
    {
        return Math.Min(run.Entries.Count, run.Degree + 1);
    }

    #endregion

    #region Tools

    private async Task<ProofResultBatchData> WorkAsync(ProofBatchData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        ProofPackageRules.EnsureAcceptable(package, Verifications);
        EnsureMachine();

        var path = await ProofPackageTransfer.DownloadAsync(Blobs, package.EntriesBlobId, package.EntriesBytes, "a package", Logger, token, Node.Retries).ConfigureAwait(false);
        ProofPackageRules.EnsureBlob(package, path);
        var entries = ProofPackageReader.Read<TEntry>(path, Entries, package.EntryCount, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);
        ProofPackageReader.EnsureIndices([.. entries.Select(IndexOf)], package.IndexDigest);
        EnsureEntries(entries, package.Options!);
        ProofPackageRules.EnsureNamed(package, entries);

        var rows = Path.Combine(folder, ROWS_FILE);
        ProofPackageRun<TEntry> run;
        List<Guid>? exports;
        using (await Node.TurnAsync(token).ConfigureAwait(false))
        {
            using var profile = await Node.PrepareAsync(Use, progress, Logger, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!profile.IsReady)
                throw ProofNodeFaults.Of(profile, Use);

            progress.Prepared();
            if (Node.Free(folder) is >= 0 and < LEAST_DISK)
                throw ProofNodeFaults.Disk();

            // As many places as the machine holds when it has nothing else to do: other work that runs now ends before this does.
            var degree = Node.Admission.Ask(Share);
            var places = Node.Admission.Places(Share);
            Logger.LogInformation("Proof: {Entries} {Kind} in a package of {Verification}; {Reason}; {Held} process(es) of other work run now",
                entries.Count, Entries, package.Verification, degree.Reason, Node.Admission.Held);
            run = new ProofPackageRun<TEntry>
            {
                Package = package,
                // The host resolved them; one that did not must not give Lean a budget of 0, which is none.
                Options = ProofCheckOptionsRules.Resolve(package.Options!),
                Entries = entries,
                Setup = profile.Setup!.ForPackage(),
                Degree = Math.Max(1, Math.Min(places, entries.Count)),
                Folder = folder,
                Progress = progress
            };

            try
            {
                // On a thread of its own: it waits for programs.
                exports = await Task.Factory.StartNew(() => ProofExportNames.Of(Work(run, rows, token)), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).ConfigureAwait(false);
            }
            finally
            {
                if (run.Setup.Imports!.IsGivenUp)
                    Logger.LogWarning("Proof: {Reason}: what it had not begun has no answer from here", ProofLeanImports.GIVEN_UP);
            }
        }

        var sha256 = ProofPackageCodec.HashFile(rows);
        var blobId = await ProofPackageTransfer.UploadAsync(Blobs, rows, $"{entries.Count} rows", Logger, token, Node.Retries).ConfigureAwait(false);
        return new ProofResultBatchData
        {
            ResultsBlobId = blobId,
            Sha256 = sha256,
            SizeBytes = new FileInfo(rows).Length,
            ResultCount = entries.Count,
            Ticket = package.Ticket,
            Degree = run.Degree,
            Kills = run.Tally.Kills,
            Restarts = run.Tally.Restarts,
            PeakBytes = run.Tally.PeakBytes,
            ExportBlobIds = exports
        };
    }

    /// <summary>
    /// Asks the machine whether it holds a process of the work, before anything is fetched. While work of
    /// the controller's runs, a machine that is merely full now is let wait: that work gives its memory back.
    /// </summary>
    private void EnsureMachine()
    {
        var answer = Node.Admission.Ask(Share);
        if (answer.Degree > 0 || (answer.Limit != ProofDegreeLimit.Machine && Node.Admission.Held > 0))
            return;

        Logger.LogWarning("Proof: {Reason}", answer.Reason);
        throw ProofNodeFaults.Memory();
    }

    private ProofResultBatchData Fault(ProofBatchData package, ProofPackageException refused)
    {
        Logger.LogWarning("Proof: this node does not work on a package: {Code}: {Reason}", refused.Code, refused.Message);
        return new ProofResultBatchData
        {
            Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "",
            FaultCode = refused.Code,
            FaultMessage = ProofCheckMessages.Cut(refused.Message)
        };
    }

    #endregion

    #region Properties

    /// <summary>The node.</summary>
    protected ProofNode Node { get; }

    /// <summary>The exports, to and from the host's blobs.</summary>
    protected ProofExportDelivery Exports { get; }

    /// <summary>The node's log.</summary>
    protected ILogger Logger { get; }

    /// <summary>The words the package may name: what its activity does.</summary>
    protected abstract IReadOnlyCollection<string> Verifications { get; }

    /// <summary>What the entries of the package's blob are.</summary>
    protected abstract ProofPackageKind Entries { get; }

    /// <summary>What the profile is needed for.</summary>
    protected abstract ProofProfileUse Use { get; }

    /// <summary>What one process of the work may hold; 0: the profile.</summary>
    protected abstract long Share { get; }

    private IWitBlobService Blobs { get; }

    #endregion
}
