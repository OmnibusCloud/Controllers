using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The accepted rows of a run whose confirmation is asked for: all of those a confirmation can judge, or the sample
/// of them the run's options ask for (<see cref="ProofSample.Confirmed"/>). Told by the ledger alone, as the rows
/// stood once the third opinions were in, and the same for the plans and for the documents: the reviews, which come
/// after the confirmations, change nothing of which rows were asked.
/// </summary>
internal sealed class ProofAskedRows
{
    #region Constructors

    private ProofAskedRows(HashSet<int>? sampled)
    {
        Sampled = sampled;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The rows a run's options ask to confirm.
    /// </summary>
    /// <param name="ledger">The run's ledger, with the third opinions in it.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <returns>The rows.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofAskedRows> OfAsync(ProofLedger ledger, CancellationToken cancellation)
    {
        if (ledger.Data.Options.Confirm != ProofConfirm.Sample)
            return new ProofAskedRows(null);

        var eligible = new List<int>();
        using var rulings = await ProofRowRulings.OpenAsync(ledger, reviews: false).ConfigureAwait(false);
        while (rulings.Next() is { } ruling)
        {
            cancellation.ThrowIfCancellationRequested();
            if (ruling.Exports(ProofRowSettlement.Settle(ruling.State())).Count > 0)
                eligible.Add(ruling.Index);
        }

        return new ProofAskedRows([.. ProofSample.Confirmed(ledger.Data.Seed, eligible, ledger.Data.Options.ConfirmRate)]);
    }

    /// <summary>Whether an accepted row a confirmation can judge is asked for.</summary>
    /// <param name="index">The row's index.</param>
    /// <returns>False for one the sample left out.</returns>
    public bool IsAsked(int index)
    {
        return Sampled == null || Sampled.Contains(index);
    }

    /// <summary>
    /// Reads the set beside the ledger, and gives every row whose confirmation is asked for, in the set's order.
    /// </summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <param name="asked">Told of every such row, with its exports.</param>
    /// <returns>A task that ends behind the last row.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">The set could not be read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task ReadAsync(ProofLedger ledger, IWitBlobService blobs, CancellationToken cancellation, Action<ProofItemSetRow, IReadOnlyList<ProofExportBlobData>> asked)
    {
        var rows = await OfAsync(ledger, cancellation).ConfigureAwait(false);
        var path = await blobs.GetLocalPathAsync(ledger.Data.ItemsBlobId).ConfigureAwait(false);
        using var rulings = await ProofRowRulings.OpenAsync(ledger, reviews: false).ConfigureAwait(false);
        ProofPlanSetScan.Read(path, cancellation, row =>
        {
            var ruling = rulings.Of(row.Index);
            if (ruling.Exports(ProofRowSettlement.Settle(ruling.State())) is { Count: > 0 } exports && rows.IsAsked(row.Index))
                asked(row, exports);
        });
    }

    #endregion

    #region Properties

    /// <summary>The rows the sample chose; null when every one is asked for.</summary>
    private HashSet<int>? Sampled { get; }

    #endregion
}
