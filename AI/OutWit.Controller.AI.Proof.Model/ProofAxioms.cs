namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The axioms an axiom policy is made of: the standard three every proof of Mathlib may rest on,
/// and <c>sorryAx</c>, which no policy permits.
/// </summary>
public static class ProofAxioms
{
    #region Constants

    /// <summary>Propositional extensionality.</summary>
    public const string PROPEXT = "propext";

    /// <summary>The axiom of choice.</summary>
    public const string CHOICE = "Classical.choice";

    /// <summary>The soundness of quotients.</summary>
    public const string QUOT_SOUND = "Quot.sound";

    /// <summary>The axiom an unfinished proof rests on: refused whatever a policy names.</summary>
    public const string SORRY = "sorryAx";

    /// <summary>The standard three, in the order the options' default names them.</summary>
    public static readonly IReadOnlyList<string> STANDARD = [PROPEXT, CHOICE, QUOT_SOUND];

    #endregion

    #region Functions

    /// <summary>Whether a set of axioms is within the standard three.</summary>
    /// <param name="axioms">The axioms.</param>
    /// <returns>True when every axiom is one of the standard three (an empty set is).</returns>
    /// <exception cref="ArgumentNullException">There is no set.</exception>
    public static bool AreStandard(IEnumerable<string> axioms)
    {
        ArgumentNullException.ThrowIfNull(axioms);

        return axioms.All(axiom => STANDARD.Contains(axiom, StringComparer.Ordinal));
    }

    /// <summary>
    /// A policy's axioms as a set: sorted by their bytes, each once. The order a job names them in
    /// does not change what it permits, so the documents and the keys hold this form.
    /// </summary>
    /// <param name="axioms">The axioms as a job names them.</param>
    /// <returns>The axioms sorted, each once.</returns>
    /// <exception cref="ArgumentNullException">There is no list.</exception>
    public static List<string> Canonical(IEnumerable<string> axioms)
    {
        ArgumentNullException.ThrowIfNull(axioms);

        return [.. axioms.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    #endregion
}
