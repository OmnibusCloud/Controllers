using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Keys;

namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// The axiom policy in effect for a challenge's export and for the confirmations judged against it:
/// the axioms a job permits, as a set, without <c>sorryAx</c> (which no policy permits, whatever it
/// names), and whether native-evaluation axioms are permitted. The comparator compares every
/// permitted axiom in both exports and refuses a proof that rests on another, so the challenge's
/// export carries the axioms of exactly this policy (<see cref="ChallengeExportKey"/>), and so does
/// the comparator's configuration (<see cref="Ordered"/>).
/// </summary>
internal sealed class ProofConfirmPolicy
{
    #region Constants

    /// <summary>The standard policy: <c>propext</c>, <c>Classical.choice</c>, <c>Quot.sound</c>; no native axiom.</summary>
    public static readonly ProofConfirmPolicy STANDARD = Of(ProofAxioms.STANDARD, allowNative: false);

    #endregion

    #region Constructors

    private ProofConfirmPolicy(List<string> axioms, bool allowNative)
    {
        Axioms = axioms;
        Set = new HashSet<string>(axioms, StringComparer.Ordinal);
        Ordered = [.. ProofCheckExports.STANDARD_AXIOMS.Where(Set.Contains), .. axioms.Where(axiom => !ProofCheckExports.STANDARD_AXIOMS.Contains(axiom))];
        AllowNative = allowNative;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The policy a job's options state: its axioms as a set, <c>sorryAx</c> left out.
    /// </summary>
    /// <param name="permittedAxioms">The axioms the job permits, in any order, repeats allowed.</param>
    /// <param name="allowNative">Whether the job permits native-evaluation axioms.</param>
    /// <returns>The policy.</returns>
    /// <exception cref="ArgumentNullException">There is no list, or an entry of it is null.</exception>
    public static ProofConfirmPolicy Of(IEnumerable<string> permittedAxioms, bool allowNative)
    {
        ArgumentNullException.ThrowIfNull(permittedAxioms);

        var axioms = permittedAxioms.ToList();
        if (axioms.Any(axiom => axiom is null))
            throw new ArgumentNullException(nameof(permittedAxioms), "A policy names no null axiom.");

        return new ProofConfirmPolicy(ProofAxioms.Canonical(axioms.Where(axiom => axiom != ProofAxioms.SORRY)), allowNative);
    }

    /// <summary>The key a challenge's export under this policy is made and reused by (the model's <see cref="ProofKeys.ChallengeExport"/>).</summary>
    /// <param name="challengeKey">The challenge key.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException">The challenge key is null.</exception>
    public string ChallengeExportKey(string challengeKey)
    {
        return ProofKeys.ChallengeExport(challengeKey, Axioms, AllowNative);
    }

    /// <summary>The key of a confirmation of a candidate's export under this policy (the model's <see cref="ProofKeys.Confirmation"/>).</summary>
    /// <param name="challengeKey">The challenge key.</param>
    /// <param name="exportSha256">The SHA-256 of the candidate's export.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException">A key or the digest is null.</exception>
    public string ConfirmationKey(string challengeKey, string exportSha256)
    {
        return ProofKeys.Confirmation(challengeKey, exportSha256, Axioms, AllowNative, ProofConfirmEndings.VERIFIER);
    }

    #endregion

    #region Properties

    /// <summary>The permitted axioms, sorted by their bytes, each once, without <c>sorryAx</c>: the form the keys hold.</summary>
    public IReadOnlyList<string> Axioms { get; }

    /// <summary>The permitted axioms as a set, for the targets of an export (<see cref="ProofCheckExports.Targets"/>).</summary>
    public IReadOnlySet<string> Set { get; }

    /// <summary>The permitted axioms in the order an export's targets name them: the standard three in the comparator's order, then the others by name.</summary>
    public IReadOnlyList<string> Ordered { get; }

    /// <summary>Whether native-evaluation axioms are permitted.</summary>
    public bool AllowNative { get; }

    #endregion
}
