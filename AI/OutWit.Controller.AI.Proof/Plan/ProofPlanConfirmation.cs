namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// One confirmation the plan asks for: its key (the challenge key, the export's SHA-256, the axiom
/// policy, the verifier), the export it judges with what its row states, the challenge's export it
/// is judged against (by that export's key), and every row it answers for: rows that returned the
/// same export for the same challenge share one confirmation.
/// </summary>
internal sealed class ProofPlanConfirmation
{
    #region Properties

    /// <summary>The confirmation key.</summary>
    public required string Key { get; init; }

    /// <summary>The challenge key of its rows.</summary>
    public required string ChallengeKey { get; init; }

    /// <summary>The key of the challenge's export it is judged against: the challenge key under the job's policy.</summary>
    public required string ChallengeExportKey { get; init; }

    /// <summary>The theorem, by its full name.</summary>
    public required string Theorem { get; init; }

    /// <summary>The SHA-256 of the export it judges, as its rows state it.</summary>
    public required string ExportSha256 { get; init; }

    /// <summary>The size of that export, in bytes, as its first row states it.</summary>
    public required long ExportBytes { get; init; }

    /// <summary>The indices of the rows it answers for, in order.</summary>
    public required IReadOnlyList<int> Rows { get; init; }

    #endregion
}
