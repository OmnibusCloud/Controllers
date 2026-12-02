using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The identity of a challenge as it elaborates: the same text can elaborate otherwise under
/// other <c>open</c> entries, another profile, another assembly of its text or another budget,
/// so items are grouped, and a challenge is elaborated and exported once, by this key and not by
/// the text. The key is the SHA-256 of a canonical encoding, in this order, of: the profile's
/// manifest digest, the assembler's version (<see cref="ASSEMBLER"/>), the challenge's text, the
/// item's <c>open</c> entries in their order, and the challenge's budget (the profile's 200,000
/// heartbeats, <see cref="ProofLangHeader.CHALLENGE_MAX_HEARTBEATS"/>, never an item's).
/// <para>
/// The encoding keeps every field's boundary: it starts with the name of the encoding, and each
/// text is its length in bytes (eight bytes, little-endian) and its UTF-8 bytes; the entries are
/// their count and then each entry so; the budget is eight bytes, little-endian. So no two
/// different sets of fields encode to the same bytes: <c>("ab", "c")</c> is not <c>("a", "bc")</c>,
/// the entry <c>"A B"</c> is not the two entries <c>"A"</c> and <c>"B"</c>, and the order of the
/// entries counts. A plain internal type: no wire type is made of it here.
/// </para>
/// </summary>
internal sealed class ProofChallengeKey
{
    #region Constants

    /// <summary>
    /// The version of the assembly of a challenge's text, in the key: the text of the module the
    /// challenge is elaborated and exported in alone (<see cref="ProofChallengeText"/>). A change of
    /// that text is a new version, and with it new keys.
    /// </summary>
    public const string ASSEMBLER = "proof-challenge-text/1";

    /// <summary>The name of the encoding, its first field.</summary>
    public const string ENCODING = "proof-challenge-key/1";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    #endregion

    #region Constructors

    private ProofChallengeKey(string value, string profile, string assembler, string challenge, IReadOnlyList<string> open, long budget)
    {
        Value = value;
        Profile = profile;
        Assembler = assembler;
        Challenge = challenge;
        Open = open;
        Budget = budget;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The key of a challenge as the sanitizer accepted it, under its item's <c>open</c> entries,
    /// with this controller's assembler and the profile's budget of a challenge.
    /// </summary>
    /// <param name="profile">The digest of the profile's manifest.</param>
    /// <param name="challenge">The challenge.</param>
    /// <param name="open">The item's <c>open</c> entries as the sanitizer accepted them, in order; null: none.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException">The profile or the challenge is null.</exception>
    public static ProofChallengeKey Of(string profile, ProofLangChallenge challenge, IReadOnlyList<ProofLangOpen>? open = null)
    {
        ArgumentNullException.ThrowIfNull(challenge);

        return Of(profile, ASSEMBLER, challenge.Text, (open ?? []).Select(entry => entry.Text).ToList(), ProofLangHeader.CHALLENGE_MAX_HEARTBEATS);
    }

    /// <summary>
    /// The key of the fields themselves.
    /// </summary>
    /// <param name="profile">The digest of the profile's manifest.</param>
    /// <param name="assembler">The assembler's version.</param>
    /// <param name="challenge">The challenge's text.</param>
    /// <param name="open">The <c>open</c> entries, in order.</param>
    /// <param name="budget">The challenge's budget, in heartbeats.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException">A text or the entries are null.</exception>
    /// <exception cref="ArgumentException">A text is not well-formed (half of a surrogate pair).</exception>
    public static ProofChallengeKey Of(string profile, string assembler, string challenge, IReadOnlyList<string> open, long budget)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(assembler);
        ArgumentNullException.ThrowIfNull(challenge);
        ArgumentNullException.ThrowIfNull(open);

        var entries = open.ToList();
        using var bytes = new MemoryStream();
        Text(bytes, ENCODING);
        Text(bytes, profile);
        Text(bytes, assembler);
        Text(bytes, challenge);
        Number(bytes, entries.Count);
        foreach (var entry in entries)
            Text(bytes, entry ?? throw new ArgumentNullException(nameof(open), "An open entry is null."));

        Number(bytes, budget);
        var value = Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
        return new ProofChallengeKey(value, profile, assembler, challenge, entries, budget);
    }

    /// <summary>The key's value.</summary>
    /// <returns>The SHA-256, in lower-case hex.</returns>
    public override string ToString()
    {
        return Value;
    }

    #endregion

    #region Tools

    private static void Text(Stream bytes, string text)
    {
        byte[] encoded;
        try
        {
            encoded = UTF8.GetBytes(text);
        }
        catch (EncoderFallbackException exception)
        {
            throw new ArgumentException("A field of a challenge's key is not well-formed text.", nameof(text), exception);
        }

        Number(bytes, encoded.Length);
        bytes.Write(encoded);
    }

    private static void Number(Stream bytes, long number)
    {
        Span<byte> field = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(field, number);
        bytes.Write(field);
    }

    #endregion

    #region Properties

    /// <summary>The key: the SHA-256 of the encoding, in lower-case hex.</summary>
    public string Value { get; }

    /// <summary>The digest of the profile's manifest.</summary>
    public string Profile { get; }

    /// <summary>The assembler's version.</summary>
    public string Assembler { get; }

    /// <summary>The challenge's text.</summary>
    public string Challenge { get; }

    /// <summary>The <c>open</c> entries, in order.</summary>
    public IReadOnlyList<string> Open { get; }

    /// <summary>The challenge's budget, in heartbeats.</summary>
    public long Budget { get; }

    #endregion
}
