using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model.Keys;

/// <summary>
/// The two keys a <c>check</c> run groups its work by. The same challenge text can elaborate
/// differently under other <c>open</c> entries, so items are grouped by a key, not by text.
/// <list type="bullet">
/// <item>The <b>challenge key</b>: items of one key go to one package, and the challenge is
/// elaborated and exported once per key. It is the SHA-256 of a canonical encoding of the profile's
/// manifest digest, the assembler's version, the challenge's text, the item's <c>open</c> entries
/// in order, and the challenge's budget (the profile's, never the item's).</item>
/// <item>The <b>confirmation key</b>: confirmations are made, and deduplicated, by it. It adds to
/// the challenge key the candidate export's SHA-256, the axiom policy and the verifier's
/// identity.</item>
/// </list>
/// The encoding keeps every field's boundary and every list's order, and starts with a version
/// byte (<see cref="ENCODING_VERSION"/>); the two keys are encoded under different names, so a
/// challenge key is never a confirmation key. Pure functions: the same inputs give the same key on
/// the application, on the host and on a node.
/// </summary>
public static class ProofKeys
{
    #region Constants

    /// <summary>The version of the canonical encoding: its first byte. Another encoding is another version.</summary>
    public const byte ENCODING_VERSION = 1;

    /// <summary>The name the challenge key's encoding is written under.</summary>
    private const string CHALLENGE = "proof.challenge";

    /// <summary>The name the confirmation key's encoding is written under.</summary>
    private const string CONFIRMATION = "proof.confirmation";

    #endregion

    #region Functions

    /// <summary>The challenge key of an item.</summary>
    /// <param name="profileManifestSha256">The SHA-256 of the profile's environment manifest.</param>
    /// <param name="assemblerVersion">The version of the assembler that makes the item's text.</param>
    /// <param name="challenge">The challenge's text, as the item gave it.</param>
    /// <param name="open">The item's <c>open</c> entries in order, each as the sanitizer accepted it.</param>
    /// <param name="budget">The challenge's budget of heartbeats: the profile's (<see cref="ProofLangHeader.CHALLENGE_MAX_HEARTBEATS"/>), never the item's.</param>
    /// <returns>The key: 64 lower-case hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException">A text or the list is null, or an entry of it.</exception>
    public static string Challenge(string profileManifestSha256, string assemblerVersion, string challenge, IReadOnlyList<string> open, long budget)
    {
        return ChallengeEncoding(profileManifestSha256, assemblerVersion, challenge, open, budget).Key();
    }

    /// <summary>The confirmation key of an accepted item's export.</summary>
    /// <param name="challengeKey">The item's challenge key (<see cref="Challenge"/>).</param>
    /// <param name="exportSha256">The SHA-256 of the candidate's export.</param>
    /// <param name="permittedAxioms">The axiom policy's names; their order and repeats do not matter (a policy is a set).</param>
    /// <param name="allowNative">Whether the policy permits native-evaluation axioms.</param>
    /// <param name="verifier">The verifier's identity: its program and version (for example <c>lake comparator 4.36.0</c>).</param>
    /// <returns>The key: 64 lower-case hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException">A text or the list is null, or an entry of it.</exception>
    public static string Confirmation(string challengeKey, string exportSha256, IReadOnlyList<string> permittedAxioms, bool allowNative, string verifier)
    {
        return ConfirmationEncoding(challengeKey, exportSha256, permittedAxioms, allowNative, verifier).Key();
    }

    /// <summary>The canonical encoding of a challenge key, before its SHA-256.</summary>
    /// <param name="profileManifestSha256">The SHA-256 of the profile's environment manifest.</param>
    /// <param name="assemblerVersion">The assembler's version.</param>
    /// <param name="challenge">The challenge's text.</param>
    /// <param name="open">The item's <c>open</c> entries in order.</param>
    /// <param name="budget">The challenge's budget of heartbeats.</param>
    /// <returns>The writer holding the encoding.</returns>
    internal static ProofKeyWriter ChallengeEncoding(string profileManifestSha256, string assemblerVersion, string challenge, IReadOnlyList<string> open, long budget)
    {
        ArgumentNullException.ThrowIfNull(profileManifestSha256);
        ArgumentNullException.ThrowIfNull(assemblerVersion);
        ArgumentNullException.ThrowIfNull(challenge);
        ThrowIfNullEntries(open);

        return new ProofKeyWriter(ENCODING_VERSION, CHALLENGE)
            .Text(profileManifestSha256)
            .Text(assemblerVersion)
            .Text(challenge)
            .Texts(open)
            .Number(budget);
    }

    /// <summary>The canonical encoding of a confirmation key, before its SHA-256.</summary>
    /// <param name="challengeKey">The item's challenge key.</param>
    /// <param name="exportSha256">The SHA-256 of the candidate's export.</param>
    /// <param name="permittedAxioms">The axiom policy's names.</param>
    /// <param name="allowNative">Whether native-evaluation axioms are permitted.</param>
    /// <param name="verifier">The verifier's identity.</param>
    /// <returns>The writer holding the encoding.</returns>
    internal static ProofKeyWriter ConfirmationEncoding(string challengeKey, string exportSha256, IReadOnlyList<string> permittedAxioms, bool allowNative, string verifier)
    {
        ArgumentNullException.ThrowIfNull(challengeKey);
        ArgumentNullException.ThrowIfNull(exportSha256);
        ArgumentNullException.ThrowIfNull(verifier);
        ThrowIfNullEntries(permittedAxioms);

        return new ProofKeyWriter(ENCODING_VERSION, CONFIRMATION)
            .Text(challengeKey)
            .Text(exportSha256)
            .Texts(ProofAxioms.Canonical(permittedAxioms))
            .Flag(allowNative)
            .Text(verifier);
    }

    private static void ThrowIfNullEntries(IReadOnlyList<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (texts.Any(text => text is null))
            throw new ArgumentNullException(nameof(texts), "A list of a key holds no null entry.");
    }

    #endregion
}
