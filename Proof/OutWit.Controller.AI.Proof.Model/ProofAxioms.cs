namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The axioms an axiom policy is made of: the standard three every proof of Mathlib may rest on,
/// <c>sorryAx</c>, which no policy permits, and those that stand for a native evaluation.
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

    /// <summary>The axioms of Lean's core a native evaluation rests on (the controller's Lean module calls the same ones native).</summary>
    private static readonly IReadOnlyList<string> NATIVE = ["Lean.ofReduceBool", "Lean.ofReduceNat", "Lean.trustCompiler"];

    /// <summary>The part of a name that marks an axiom <c>native_decide</c> left for one computation.</summary>
    private const string NATIVE_PART = "_native";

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
    /// Whether an axiom stands for a native evaluation: Lean's compiler computed something, and no kernel checked it.
    /// An accepted item that rests on one (the option <c>allow_native</c>) can never be confirmed.
    /// </summary>
    /// <param name="axiom">The axiom, by its full name.</param>
    /// <returns>True for the core's three and for any name with the part <c>_native</c>.</returns>
    /// <exception cref="ArgumentNullException">The axiom is null.</exception>
    public static bool IsNative(string axiom)
    {
        ArgumentNullException.ThrowIfNull(axiom);

        return NATIVE.Contains(axiom, StringComparer.Ordinal) || axiom.Split('.').Contains(NATIVE_PART, StringComparer.Ordinal);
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

    /// <summary>
    /// The axioms an export uses as the copies of a replay found them: the union of what each copy's
    /// pre-check accepted the export with (<see cref="ProofExportCheckData.AxiomsUsed"/>), in the canonical
    /// form. This is what a certificate's <c>axiom_integrity.used</c> holds; the axioms of each main theorem
    /// alone are not found by the pre-check, which reads the export once.
    /// </summary>
    /// <param name="copies">The copies; a copy without an accepted pre-check adds nothing.</param>
    /// <returns>The axioms sorted, each once.</returns>
    /// <exception cref="ArgumentNullException">There is no list.</exception>
    public static List<string> UsedBy(IEnumerable<ProofVerificationResultData> copies)
    {
        ArgumentNullException.ThrowIfNull(copies);

        return Canonical(copies.Where(copy => copy?.Precheck is { IsAccepted: true }).SelectMany(copy => copy.Precheck!.AxiomsUsed ?? []));
    }

    #endregion
}
