using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// What <c>Proof.Plan</c> does: the packages of the run's next fan-out, made of its ledger and the set. What is sent
/// follows from the ledger alone: made again over the same ledger it is the same entries in the same packages,
/// under tickets of their own.
/// </summary>
internal static class ProofPlan
{
    #region Constants

    /// <summary>The fan-outs it plans: all but the first, which <c>Proof.Split</c> makes before there is an answer.</summary>
    public static readonly IReadOnlyList<ProofFanOut> PLANNED = [.. ProofFanOut.ALL.Where(fanOut => fanOut != ProofFanOut.ITEMS)];

    #endregion

    #region Functions

    /// <summary>
    /// Makes the packages of a fan-out.
    /// </summary>
    /// <param name="run">The run's ledger.</param>
    /// <param name="fanOut">The fan-out: the run's next.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The packages, in the plan's order; none when there is nothing to send.</returns>
    /// <exception cref="InvalidOperationException">The script's order is not a run's, or the ledger is not of this run.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> RunAsync(Guid run, ProofFanOut fanOut, ProofHostCall call)
    {
        var ledger = await ProofLedger.OpenAsync(run, call.Blobs).ConfigureAwait(false);
        ledger.EnsureNext(fanOut);

        var packages = fanOut.Entries switch
        {
            ProofPackageKind.Challenges => await ProofPlanChallenges.RunAsync(ledger, fanOut, call).ConfigureAwait(false),
            ProofPackageKind.Confirmations => await ProofPlanConfirmations.RunAsync(ledger, fanOut, call).ConfigureAwait(false),
            _ => await ProofPlanItems.RunAsync(ledger, fanOut, call).ConfigureAwait(false)
        };

        call.Report(1, ProofRunProgress.Sent(fanOut, packages.Sum(package => package.EntryCount), packages.Count));
        return packages;
    }

    #endregion
}
