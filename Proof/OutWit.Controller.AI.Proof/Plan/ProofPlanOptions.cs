using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// What a <c>check</c> run of this controller asks of its options beyond their ranges
/// (<see cref="ProofCheckOptionsRules"/>): the profile is the controller's own, and the axiom policy names
/// no axiom that profile lacks.
/// <para>
/// The comparator asks the challenge's export for every axiom a policy permits, and the toolchain's exporter
/// cannot export one that does not exist: under such a policy no challenge could be exported and no
/// accepted item confirmed, however good its proof. It would permit nothing either, since no item can rest
/// on it. <c>sorryAx</c> and the axioms of a native evaluation never reach the exporter by their names
/// (<see cref="ProofConfirmPolicy"/>), so they are no problem here; the preflight says what naming them does.
/// </para>
/// </summary>
internal static class ProofPlanOptions
{
    #region Constants

    /// <summary>The sentence of a profile that is not the controller's.</summary>
    public const string PROFILE_PROBLEM = "'profile' names a profile this controller does not have; it has '" + ProofProfilePins.ID + "'";

    /// <summary>The most characters of an axiom's name a sentence shows.</summary>
    private const int MAX_SHOWN = 64;

    #endregion

    #region Functions

    /// <summary>
    /// Says what keeps a run with these options from starting.
    /// </summary>
    /// <param name="options">The options, as given.</param>
    /// <returns>One sentence a problem; none when a run would start.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static IReadOnlyList<string> Problems(ProofCheckOptionsData options)
    {
        var problems = ProofCheckOptionsRules.Check(options).ToList();
        if (!string.IsNullOrEmpty(options.Profile) && !string.Equals(options.Profile, ProofProfilePins.ID, StringComparison.Ordinal))
            problems.Add(PROFILE_PROBLEM);

        var readable = ProofCheckOptionsRules.Readable(options);
        var lacking = ProofConfirmPolicy.Of(readable.PermittedAxioms, readable.AllowNative).Axioms.Where(axiom => !ProofProfilePins.Axioms.Contains(axiom)).ToList();
        if (lacking.Count > 0)
            problems.Add($"'permitted_axioms' names {Names(lacking)}: the profile has no such axiom, so no challenge could be exported under this policy and no accepted item confirmed");

        return problems;
    }

    /// <summary>
    /// Holds the options of a run that is to start to what <see cref="Problems"/> looks at.
    /// </summary>
    /// <param name="options">The options, as given.</param>
    /// <exception cref="InvalidOperationException">A run with these options does not start: the words say why.</exception>
    public static void EnsureRunnable(ProofCheckOptionsData options)
    {
        var problems = Problems(options);
        if (problems.Count > 0)
            throw new InvalidOperationException($"The run's options are refused: {string.Join("; ", problems)}.");
    }

    #endregion

    #region Tools

    private static string Names(IReadOnlyList<string> axioms)
    {
        var first = axioms[0];
        if (first.Length > MAX_SHOWN)
            first = first[..(char.IsHighSurrogate(first[MAX_SHOWN - 1]) ? MAX_SHOWN - 1 : MAX_SHOWN)] + "...";

        return axioms.Count == 1 ? $"'{first}'" : $"'{first}' and {axioms.Count - 1} more";
    }

    #endregion
}
