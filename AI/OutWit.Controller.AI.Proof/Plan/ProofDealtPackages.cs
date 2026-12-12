using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// Stores what a fan-out sends as packages it is dealt into (<see cref="ProofPlanPackages"/>): the items of a run and
/// those sent again, and the challenges, whose work a machine shares nothing of either. The cut is the fan-out's: once
/// a package for the items, copied for the others.
/// </summary>
internal static class ProofDealtPackages
{
    #region Functions

    /// <summary>
    /// Deals the entries of a spool into packages and stores them.
    /// </summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="spool">The entries, in their order.</param>
    /// <param name="fanOut">The fan-out that sends them.</param>
    /// <param name="index">An entry's index.</param>
    /// <param name="options">The run's options, resolved.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="folder">A folder of the caller's own.</param>
    /// <param name="cancellation">The job's cancellation, looked at before every package.</param>
    /// <returns>The packages' references, in the plan's order; none without an entry.</returns>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> PublishAsync<T>(ProofEntrySpool<T> spool, ProofFanOut fanOut, Func<T, int> index, ProofCheckOptionsData options, IWitBlobService blobs,
        string folder, CancellationToken cancellation) where T : class
    {
        var plan = ProofPlanPackages.Of(spool.Count, fanOut.Copies);
        var packages = new List<ProofBatchData>(plan.Count);
        for (var package = 0; package < plan.Count; package++)
        {
            cancellation.ThrowIfCancellationRequested();
            var entries = plan.ItemsOf(package).Select(spool.Read).ToList();
            packages.Add(await ProofPackages.PublishAsync(blobs, folder, fanOut.Entries, fanOut.Verification, entries, index, options).ConfigureAwait(false));
        }

        return packages;
    }

    #endregion
}
