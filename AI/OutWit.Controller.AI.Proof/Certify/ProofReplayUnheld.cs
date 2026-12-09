using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// A step no machine of the group could hold: every copy of each of its packages, in its first round and in the round
/// that sent it again, came back with the node's fault <c>memory_insufficient</c>, and no copy was lost or ran. Such a
/// step is <c>unavailable</c> as any step none ran; the certificate also says which, and the memory no machine had free.
/// When its packages carried a cap (<c>compare</c>'s and <c>kernel</c>'s, from the exports' sizes, or the job's own) that
/// is the cap they ran under. When they carried none, it is what the work needs of a machine: for the compiled form's
/// export the share its exporter asks from the archive's size; for the others the least memory the planner sends their
/// activity to a machine with.
/// </summary>
internal static class ProofReplayUnheld
{
    #region Functions

    /// <summary>Notes on a step the memory no machine could hold its packages with: their cap, or what their work needs.</summary>
    /// <param name="step">The step, settled from its packages.</param>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="entries">The step's packages and their rulings.</param>
    public static void Note(ProofStepData step, ProofReplayLedger ledger, IReadOnlyList<ProofReplayEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(entries);

        if (entries.Count == 0 || !entries.All(Unheld))
            return;

        if (entries.All(entry => entry.Record.Caps is { MemoryBytes: > 0 }))
            step.UnheldCap = entries.Max(entry => entry.Record.Caps!.MemoryBytes);
        else
            step.UnheldNeed = entries.Max(entry => Need(ledger, entry));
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

    /// <summary>What the work of a package without a cap needs of a machine.</summary>
    private static long Need(ProofReplayLedger ledger, ProofReplayEntry entry)
    {
        return entry.Verification switch
        {
            ProofResultWords.EXPORT_COMPILED => Math.Max(ProofCompiledExportRequest.DEFAULT_SHARE, ProofCompiledExportRequest.ShareOf(ledger.Data.Inputs.ProjectBytes)),
            ProofResultWords.PROFILE => (long)ProofNodeNeeds.TOOLCHAIN_RAM_MB << 20,
            _ => (long)ProofNodeNeeds.PROFILE_RAM_MB << 20
        };
    }

    #endregion
}
