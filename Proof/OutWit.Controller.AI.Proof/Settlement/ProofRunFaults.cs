using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The end of a run no machine could work for. A package that comes back as a node's fault is one without an
/// answer: its items go out again, and when nothing comes of that either their rows say <c>no_result</c> and the
/// code. When that is all that came back, for every package of both rounds, and at least two results said it of
/// one package, thousands of such rows would tell a person nothing: the run ends in words that say what the
/// machines said and whose matter it is. One machine's word is never enough for it: on a pool of one the
/// documents are written, each row with its code.
/// </summary>
internal static class ProofRunFaults
{
    #region Constants

    /// <summary>
    /// The codes that say what the server sent was not right: a package another version of the controller made, or
    /// one that is not whole. Sending it again cannot help, and no machine and no item has to do with it.
    /// </summary>
    public static readonly IReadOnlyList<string> OF_THE_SERVER =
    [
        ProofResultWords.VERSION_MISMATCH, ProofResultWords.PACKAGE_INVALID, ProofResultWords.TICKET_INVALID, ProofResultWords.PACKAGE_TOO_LARGE, ProofResultWords.PACKAGE_HASH_MISMATCH,
        ProofResultWords.PACKAGE_UNREADABLE, ProofResultWords.PACKAGE_MISMATCH
    ];

    #endregion

    #region Functions

    /// <summary>
    /// Ends a run whose first two fan-outs brought nothing but the faults of machines.
    /// </summary>
    /// <param name="ledger">The ledger with both of them.</param>
    /// <exception cref="InvalidOperationException">No machine could work on anything: the words say what they said.</exception>
    public static void EnsureWorkable(ProofLedgerData ledger)
    {
        var items = ledger.Sections[ProofFanOut.ITEMS.Place];
        var repairs = ledger.Sections[ProofFanOut.REPAIRS.Place];

        // A row that was taken, or a result that was refused, is something else than a machine that could not work.
        if (repairs.Faulted == 0 || items.Rows + repairs.Rows > 0 || items.Rejected.Count + repairs.Rejected.Count > 0)
            return;

        var codes = ProofResultWords.NODE_FAULTS
            .Select(code => ProofCountData.Of(code, items.Faults.Concat(repairs.Faults).Where(fault => fault.Name == code).Sum(fault => fault.Count)))
            .Where(fault => fault.Count > 0)
            .ToList();

        var ofTheServer = codes.Count(code => OF_THE_SERVER.Contains(code.Name, StringComparer.Ordinal));
        var whose = ofTheServer == codes.Count ? "What the server sent was not right for them: neither the items nor the machines have to do with it. "
                                                 + (codes.Exists(code => code.Name == ProofResultWords.VERSION_MISMATCH)
                                                     ? $"They run another version of the Proof controller than the server ({ControllerBuildInfo.VERSION}); the run can be started again once both have the same."
                                                     : "It is a fault of the Proof controller on the server, whose log has more; please report it.")
            : ofTheServer == 0 ? "The machines could not do such work now: the items have nothing to do with it. 'Proof.Capabilities' says what a machine needs, and the run can be started again once there are such machines."
            : "Some of it is the server's matter and some the machines'; the items have nothing to do with it. The server's log has more.";

        throw new InvalidOperationException($"No machine could work on this run: not one of its {items.Entries} items has an answer, and every package came back with a fault, "
                                            + $"twice ({string.Join(", ", codes.Select(code => $"{code.Name}: {code.Count}"))}). {whose}");
    }

    #endregion
}
