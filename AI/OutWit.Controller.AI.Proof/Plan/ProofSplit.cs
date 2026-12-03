using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// Makes the packages a run sends first: the set read once, as the preflight reads it, its taken items dealt
/// over the packages (<see cref="ProofPlanPackages"/>), and each package stored as a blob. The same set gives
/// packages of the same entries, byte for byte; only their tickets and blobs are others. The host holds the
/// items of one package in memory, and those of the set in a file of its own.
/// </summary>
internal sealed class ProofSplit
{
    #region Constants

    /// <summary>The words of a set without a row.</summary>
    public const string EMPTY = "The item set has no row.";

    #endregion

    #region Constructors

    private ProofSplit(ProofItemSetSummary summary, IReadOnlyList<ProofBatchData> packages)
    {
        Summary = summary;
        Packages = packages;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a set and stores its packages.
    /// </summary>
    /// <param name="path">The set's local file.</param>
    /// <param name="options">The run's options as given.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="folder">A folder of the caller's own, for the working files; they are removed.</param>
    /// <param name="cancellation">The job's cancellation, looked at before every row and every package.</param>
    /// <returns>What the set came to, and the packages; none when every row was refused.</returns>
    /// <exception cref="InvalidOperationException">The options are refused, or the set has no row.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofSplit> RunAsync(string path, ProofCheckOptionsData options, IWitBlobService blobs, string folder, CancellationToken cancellation = default)
    {
        ProofPlanOptions.EnsureRunnable(options);

        using var spool = new ProofItemSpool(folder);
        var summary = ProofPlanSetScan.Read(path, cancellation, row => spool.Append(row.Item!)).Summary;
        if (summary.Rows == 0)
            throw new InvalidOperationException(EMPTY);

        var resolved = ProofCheckOptionsRules.Resolve(options);
        var plan = ProofPlanPackages.Of(spool.Count);
        var packages = new List<ProofBatchData>(plan.Count);
        for (var package = 0; package < plan.Count; package++)
        {
            cancellation.ThrowIfCancellationRequested();
            var items = plan.ItemsOf(package).Select(spool.Read).ToList();
            packages.Add(await ProofPackages.PublishAsync(blobs, folder, ProofPackageKind.Items, ProofResultWords.CHECK, items, item => item.Index, resolved).ConfigureAwait(false));
        }

        return new ProofSplit(summary, packages);
    }

    #endregion

    #region Properties

    /// <summary>The rows, taken and refused, the bytes read and their digest.</summary>
    public ProofItemSetSummary Summary { get; }

    /// <summary>The packages' references, in the plan's order.</summary>
    public IReadOnlyList<ProofBatchData> Packages { get; }

    #endregion
}
