namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// A row of a <c>check</c> run as the plan of checks reads it, after the first answers settled:
/// its index in the item set, its status and the first answer's verdict (words of the documents),
/// its challenge key and theorem, and the export an accepted row returned, as its row states it.
/// </summary>
internal sealed class ProofPlanRow
{
    #region Properties

    /// <summary>The row's index in the item set, from 0.</summary>
    public required int Index { get; init; }

    /// <summary>The row's status: <c>ok</c> (a node answered), <c>refused</c> (no node saw it), <c>no_result</c>, <c>disputed</c>.</summary>
    public required string Status { get; init; }

    /// <summary>The first answer's verdict; empty when there is none.</summary>
    public string Verdict { get; init; } = "";

    /// <summary>The item's challenge key; empty when the set refused the item.</summary>
    public string ChallengeKey { get; init; } = "";

    /// <summary>The theorem, by its full name: the challenge's.</summary>
    public string Theorem { get; init; } = "";

    /// <summary>The SHA-256 of the export an accepted row returned; empty when there is none.</summary>
    public string ExportSha256 { get; init; } = "";

    /// <summary>The size of that export, in bytes.</summary>
    public long ExportBytes { get; init; }

    #endregion
}
