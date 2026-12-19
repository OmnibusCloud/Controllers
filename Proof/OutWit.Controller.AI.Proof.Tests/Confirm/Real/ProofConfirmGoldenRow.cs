using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// One golden item of the confirmations' run: the check's word for it, its export and its
/// challenge's, the confirmation, or what kept it from one; and the row written for the count
/// across the parts of the run.
/// </summary>
internal sealed class ProofConfirmGoldenRow
{
    #region Functions

    /// <summary>The row in words, for the log.</summary>
    /// <returns>The words.</returns>
    public string Describe()
    {
        var confirmation = Confirmation == null
            ? "no confirmation"
            : $"{Confirmation.Result} {Confirmation.Code} ({Confirmation.Execution}{(Confirmation.Refusal.Length > 0 ? ", refused " + Confirmation.Refusal : "")}): {Confirmation.Message}";
        return $"{Id}: {Verdict}; {confirmation}{(Problem.Length > 0 ? "; " + Problem : "")}";
    }

    /// <summary>The row as it is written: words, digests, time and memory, no folder and no machine.</summary>
    /// <returns>The fields.</returns>
    public Dictionary<string, object?> Fields()
    {
        return new Dictionary<string, object?>
        {
            ["id"] = Id,
            ["verdict"] = Verdict,
            ["export_sha256"] = Export?.Sha256,
            ["export_bytes"] = Export?.Bytes,
            ["challenge_export_sha256"] = ChallengeExport?.Sha256,
            ["confirmation"] = Confirmation?.Result,
            ["code"] = Confirmation?.Code,
            ["outcome"] = Confirmation?.Outcome,
            ["execution"] = Confirmation?.Execution,
            ["refusal"] = Confirmation?.Refusal,
            ["seconds"] = Confirmation == null ? null : Math.Round(Confirmation.Seconds, 3),
            ["peak_memory"] = Confirmation?.PeakMemory,
            ["problem"] = Problem.Length > 0 ? Problem : null
        };
    }

    #endregion

    #region Properties

    /// <summary>The item's id.</summary>
    public required string Id { get; init; }

    /// <summary>The check's word: its verdict, or its execution where there is none.</summary>
    public required string Verdict { get; init; }

    /// <summary>The item's export; null when the check did not accept it.</summary>
    public ProofLeanExportResult? Export { get; init; }

    /// <summary>The challenge's export; null when there was no confirmation.</summary>
    public ProofLeanExportResult? ChallengeExport { get; init; }

    /// <summary>The confirmation; null when there was none.</summary>
    public ProofConfirmResult? Confirmation { get; init; }

    /// <summary>What kept an accepted item from a confirmation; empty when nothing.</summary>
    public string Problem { get; init; } = "";

    #endregion
}
