namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The plan of checks of a <c>check</c> run, made once after the first answers settled: the
/// confirmations, each once for its key, in packages; the accepted rows the sample left out
/// (<c>not_asked</c>) and those without an export to judge (<c>unavailable</c>); the rows sampled
/// for a re-check, with how many were eligible, in packages of their challenge keys. Every list of
/// indices is in order. A plain internal type: the activities make their packages of it.
/// </summary>
internal sealed class ProofPlan
{
    #region Properties

    /// <summary>The confirmations, one for each confirmation key, in the order of their packages.</summary>
    public required IReadOnlyList<ProofPlanConfirmation> Confirmations { get; init; }

    /// <summary>The packages of confirmations: each at most the package size, the confirmations of one challenge's export together where they fit.</summary>
    public required IReadOnlyList<IReadOnlyList<ProofPlanConfirmation>> ConfirmationPackages { get; init; }

    /// <summary>The accepted rows <c>confirm: sample</c> left out: their confirmation is <c>not_asked</c>.</summary>
    public required IReadOnlyList<int> NotAsked { get; init; }

    /// <summary>The accepted rows chosen for a confirmation that returned no export: their confirmation is <c>unavailable</c>.</summary>
    public required IReadOnlyList<int> Unavailable { get; init; }

    /// <summary>How many rows a re-check could sample: the settled rows of one of the verdicts of <see cref="ProofPlanChecks.ELIGIBLE"/>.</summary>
    public required int Eligible { get; init; }

    /// <summary>The rows sampled for a re-check: the indices the report records.</summary>
    public required IReadOnlyList<int> Rechecks { get; init; }

    /// <summary>The packages of re-checks: row indices, each package at most the package size, the rows of one challenge key together where they fit.</summary>
    public required IReadOnlyList<IReadOnlyList<int>> RecheckPackages { get; init; }

    #endregion
}
