namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// How many Lean processes of the <c>check</c> profile a machine runs at once, what decided it,
/// and why, in words: a degree of 0 says why the machine cannot run <c>check</c>.
/// </summary>
internal sealed class ProofDegreeAnswer
{
    #region Properties

    /// <summary>How many processes at once; 0: none.</summary>
    public required int Degree { get; init; }

    /// <summary>What decided it.</summary>
    public required ProofDegreeLimit Limit { get; init; }

    /// <summary>Why, in words, with the figures it was decided by.</summary>
    public required string Reason { get; init; }

    #endregion
}
