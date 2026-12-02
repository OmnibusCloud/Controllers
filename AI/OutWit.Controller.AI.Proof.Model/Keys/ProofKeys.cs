using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model.Keys;

/// <summary>
/// The keys a <c>check</c> run groups its work by. The same challenge text can elaborate
/// differently under other <c>open</c> entries, so items are grouped by a key, not by text.
/// <list type="bullet">
/// <item>The <b>challenge key</b>: items of one key go to one package, and the challenge is
/// elaborated once per key. It is the SHA-256 of a canonical encoding of the profile's manifest
/// digest, the assembler's version, the challenge's text, the item's <c>open</c> entries in order,
/// and the challenge's budget (the profile's, never the item's).</item>
/// <item>The <b>challenge export key</b>: a challenge's export is made, and reused, by it. The
/// comparator compares every permitted axiom in both exports, so a challenge's export carries the
/// axioms of one policy: the key adds to the challenge key the axiom policy, as the confirmation key
/// encodes it.</item>
/// <item>The <b>confirmation key</b>: confirmations are made, and deduplicated, by it. It adds to
/// the challenge key the candidate export's SHA-256, the axiom policy and the verifier's
/// identity.</item>
/// </list>
/// The encoding keeps every field's boundary and every list's order, and starts with a version
/// byte (<see cref="ENCODING_VERSION"/>); each key is encoded under a name of its own, so no key of
/// one kind is ever a key of another. Pure functions: the same inputs give the same key on the
/// application, on the host and on a node.
/// </summary>
public static class ProofKeys
{
    #region Constants

    /// <summary>The version of the canonical encoding: its first byte. Another encoding is another version.</summary>
    public const byte ENCODING_VERSION = 1;

    /// <summary>The name the challenge key's encoding is written under.</summary>
    private const string CHALLENGE = "proof.challenge";

    /// <summary>The name the challenge export key's encoding is written under.</summary>
    private const string CHALLENGE_EXPORT = "proof.challenge_export";

    /// <summary>The name the confirmation key's encoding is written under.</summary>
    private const string CONFIRMATION = "proof.confirmation";

    #endregion

    #region Functions

    /// <summary>The challenge key of an item.</summary>
    /// <param name="profileManifestSha256">The SHA-256 of the profile's environment manifest.</param>
    /// <param name="assemblerVersion">The version of the assembled text's form (<see cref="ProofLangAssembler.VERSION"/>).</param>
    /// <param name="challenge">The challenge's text, as the item gave it.</param>
    /// <param name="open">The item's <c>open</c> entries in order, each as the sanitizer accepted it.</param>
    /// <param name="budget">The challenge's budget of heartbeats: the profile's (<see cref="ProofLangHeader.CHALLENGE_MAX_HEARTBEATS"/>), never the item's.</param>
    /// <returns>The key: 64 lower-case hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException">A text or the list is null, or an entry of it.</exception>
    public static string Challenge(string profileManifestSha256, int assemblerVersion, string challenge, IReadOnlyList<string> open, long budget)
    {
        return ChallengeEncoding(profileManifestSha256, assemblerVersion, challenge, open, budget).Key();
    }

    /// <summary>The key a challenge's export is made and reused by: its challenge and an axiom policy.</summary>
    /// <param name="challengeKey">The challenge key (<see cref="Challenge"/>).</param>
    /// <param name="permittedAxioms">The axiom policy's names; their order and repeats do not matter (a policy is a set).</param>
    /// <param name="allowNative">Whether the policy permits native-evaluation axioms.</param>
    /// <returns>The key: 64 lower-case hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException">A text or the list is null, or an entry of it.</exception>
    public static string ChallengeExport(string challengeKey, IReadOnlyList<string> permittedAxioms, bool allowNative)
    {
        return ChallengeExportEncoding(challengeKey, permittedAxioms, allowNative).Key();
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
    /// <param name="assemblerVersion">The version of the assembled text's form.</param>
    /// <param name="challenge">The challenge's text.</param>
    /// <param name="open">The item's <c>open</c> entries in order.</param>
    /// <param name="budget">The challenge's budget of heartbeats.</param>
    /// <returns>The writer holding the encoding.</returns>
    internal static ProofKeyWriter ChallengeEncoding(string profileManifestSha256, int assemblerVersion, string challenge, IReadOnlyList<string> open, long budget)
    {
        ArgumentNullException.ThrowIfNull(profileManifestSha256);
        ArgumentNullException.ThrowIfNull(challenge);
        ThrowIfNullEntries(open);

        return new ProofKeyWriter(ENCODING_VERSION, CHALLENGE)
            .Text(profileManifestSha256)
            .Number(assemblerVersion)
            .Text(challenge)
            .Texts(open)
            .Number(budget);
    }

    /// <summary>The canonical encoding of a challenge export key, before its SHA-256.</summary>
    /// <param name="challengeKey">The challenge key.</param>
    /// <param name="permittedAxioms">The axiom policy's names.</param>
    /// <param name="allowNative">Whether native-evaluation axioms are permitted.</param>
    /// <returns>The writer holding the encoding.</returns>
    internal static ProofKeyWriter ChallengeExportEncoding(string challengeKey, IReadOnlyList<string> permittedAxioms, bool allowNative)
    {
        ArgumentNullException.ThrowIfNull(challengeKey);
        ThrowIfNullEntries(permittedAxioms);

        return new ProofKeyWriter(ENCODING_VERSION, CHALLENGE_EXPORT)
            .Text(challengeKey)
            .Texts(ProofAxioms.Canonical(permittedAxioms))
            .Flag(allowNative);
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
