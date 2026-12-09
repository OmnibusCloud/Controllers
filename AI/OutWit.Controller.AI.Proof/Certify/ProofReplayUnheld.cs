using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// A step no machine of the group could hold: every copy of each of its packages, in its first round and in the round
/// that sent it again, came back with the node's fault <c>memory_insufficient</c>, and no copy was lost or ran. Such a
/// step is <c>unavailable</c> as any step none ran; the certificate also says which, and the memory cap no machine had
/// free: the cap its package carried (<c>compare</c>'s and <c>kernel</c>'s, from the exports' sizes, or the job's own);
/// for the compiled form's export without the job's own cap, the share its exporter asks from the archive's size; for
/// the others, the least memory the planner sends their activity to a machine with.
/// </summary>
internal static class ProofReplayUnheld
{
    #region Functions

    /// <summary>The memory cap no machine could hold a step's packages under.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="entries">The step's packages and their rulings.</param>
    /// <returns>The cap in bytes, the largest of its packages'; 0 when a copy of one of them ran, was lost, or ended otherwise.</returns>
    public static long Of(ProofReplayLedger ledger, IReadOnlyList<ProofReplayEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(entries);

        if (entries.Count == 0 || !entries.All(Unheld))
            return 0;

        return entries.Max(entry => Cap(ledger, entry));
    }

    #endregion

    #region Tools

    /// <summary>Whether every copy of a package, in both rounds, came back with <c>memory_insufficient</c>.</summary>
    private static bool Unheld(ProofReplayEntry entry)
    {
        var ruling = entry.Ruling;
        if (ruling.AgainCopies is not { Count: > 0 } again || ruling.Execution != ProofResultWords.UNAVAILABLE)
            return false;

        var views = ruling.FirstCopies.Concat(again).ToList();
        return views.Count >= ruling.CopiesAsked && views.All(view => view.Fault == ProofResultWords.MEMORY_INSUFFICIENT);
    }

    /// <summary>The memory cap a package asked a machine to hold.</summary>
    private static long Cap(ProofReplayLedger ledger, ProofReplayEntry entry)
    {
        if (entry.Record.Caps is { MemoryBytes: > 0 } caps)
            return caps.MemoryBytes;

        return entry.Verification switch
        {
            ProofResultWords.EXPORT_COMPILED => Math.Max(ProofCompiledExportRequest.DEFAULT_SHARE, ProofCompiledExportRequest.ShareOf(ledger.Data.Inputs.ProjectBytes)),
            ProofResultWords.PROFILE => (long)ProofNodeNeeds.TOOLCHAIN_RAM_MB << 20,
            _ => (long)ProofNodeNeeds.PROFILE_RAM_MB << 20
        };
    }

    #endregion
}
