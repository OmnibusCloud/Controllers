using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// The seeded samples of a <c>check</c> run: which rows settled on one machine's word are checked again (the accepted
/// ones and the others in two samples of their own, each of the run's <c>recheck_rate</c>), and under
/// <c>confirm: sample</c> which accepted ones are confirmed. Each row is ranked by the SHA-256 of a fixed encoding of the sample's
/// purpose, the run's seed and the row's index (the byte 1, then each text as its length in four bytes and its UTF-8
/// bytes, then the index in eight bytes, high byte first), and the rows of the lowest ranks are taken.
/// <para>
/// The seed is 32 random bytes as 64 lower-case hexadecimal digits. The server draws it when every first answer is
/// in, so no machine can tell while it answers which of its rows will be looked at again; the report says it
/// (<c>check.sample_seed</c>), so anybody can make the samples again from the results and hold the run to them.
/// </para>
/// </summary>
public static class ProofSample
{
    #region Constants

    /// <summary>The purpose of the sample of accepted rows confirmed under <c>confirm: sample</c>.</summary>
    public const string CONFIRM = "proof.plan.confirm";

    /// <summary>The purpose of the sample of settled non-accepted rows checked again.</summary>
    public const string RECHECK = "proof.plan.recheck";

    /// <summary>The purpose of the sample of settled accepted rows checked again.</summary>
    public const string RECHECK_ACCEPTED = "proof.plan.recheck.accepted";

    /// <summary>The fewest rows each sample of re-checks takes when the rate is above 0 (all, when fewer are eligible).</summary>
    public const int LEAST_RECHECKS = 50;

    /// <summary>The digits of a seed.</summary>
    public const int SEED_DIGITS = 64;

    /// <summary>The verdicts of a settled row the sample of the rows that are no acceptance may look at again.</summary>
    public static readonly IReadOnlyList<string> ELIGIBLE =
    [
        ProofResultWords.REJECTED, ProofResultWords.INCOMPLETE, ProofResultWords.AXIOMS_REFUSED, ProofResultWords.STATEMENT_MISMATCH,
        ProofResultWords.CHALLENGE_ERROR, ProofResultWords.BUDGET
    ];

    private const byte VERSION = 1;

    #endregion

    #region Functions

    /// <summary>Whether a text is a seed.</summary>
    /// <param name="seed">The text.</param>
    /// <returns>True for 64 lower-case hexadecimal digits.</returns>
    public static bool IsSeed(string? seed)
    {
        return seed is { Length: SEED_DIGITS } && seed.All(char.IsAsciiHexDigitLower);
    }

    /// <summary>The settled rows checked again.</summary>
    /// <param name="seed">The run's seed.</param>
    /// <param name="eligible">The indices of the eligible rows: settled, of a verdict of <see cref="ELIGIBLE"/>, on one machine's word.</param>
    /// <param name="rate">The run's <c>recheck_rate</c>.</param>
    /// <returns>The indices taken, in order.</returns>
    /// <exception cref="ArgumentNullException">The seed or the indices are null.</exception>
    public static IReadOnlyList<int> Rechecked(string seed, IReadOnlyCollection<int> eligible, double rate)
    {
        ArgumentNullException.ThrowIfNull(eligible);
        return Select(RECHECK, seed, eligible, Count(rate, eligible.Count, LEAST_RECHECKS));
    }

    /// <summary>The settled accepted rows checked again.</summary>
    /// <param name="seed">The run's seed.</param>
    /// <param name="eligible">The indices of the eligible rows: settled, accepted, on one machine's word.</param>
    /// <param name="rate">The run's <c>recheck_rate</c>.</param>
    /// <returns>The indices taken, in order.</returns>
    /// <exception cref="ArgumentNullException">The seed or the indices are null.</exception>
    public static IReadOnlyList<int> RecheckedAccepted(string seed, IReadOnlyCollection<int> eligible, double rate)
    {
        ArgumentNullException.ThrowIfNull(eligible);
        return Select(RECHECK_ACCEPTED, seed, eligible, Count(rate, eligible.Count, LEAST_RECHECKS));
    }

    /// <summary>
    /// The most rows the two samples of re-checks take together, however the rows fall into accepted ones and others:
    /// each takes its share and at least <see cref="LEAST_RECHECKS"/>, so together they take at most that least more
    /// than the larger of the least and the share of all the rows, and never more than there are.
    /// </summary>
    /// <param name="rate">The run's <c>recheck_rate</c>.</param>
    /// <param name="rows">How many rows could be settled.</param>
    /// <returns>The count.</returns>
    public static int MostRechecked(double rate, int rows)
    {
        if (rows <= 0 || !(rate > 0))
            return 0;

        var share = Math.Ceiling((decimal)Math.Min(rate, 1) * rows);
        return (int)Math.Min(rows, LEAST_RECHECKS + Math.Max(LEAST_RECHECKS, share));
    }

    /// <summary>The accepted rows confirmed under <c>confirm: sample</c>.</summary>
    /// <param name="seed">The run's seed.</param>
    /// <param name="eligible">The indices of the accepted rows a confirmation can judge: with an export, and on no native evaluation.</param>
    /// <param name="rate">The run's <c>confirm_rate</c>.</param>
    /// <returns>The indices taken, in order.</returns>
    /// <exception cref="ArgumentNullException">The seed or the indices are null.</exception>
    public static IReadOnlyList<int> Confirmed(string seed, IReadOnlyCollection<int> eligible, double rate)
    {
        ArgumentNullException.ThrowIfNull(eligible);
        return Select(CONFIRM, seed, eligible, Count(rate, eligible.Count, 0));
    }

    /// <summary>
    /// How many rows a share takes: none at a share of 0 (whatever the least is), else the share of
    /// the eligible rounded up, at least <paramref name="least"/>, and never more than are eligible.
    /// The share is reckoned in decimal, so a rate written with few digits gives its exact count.
    /// </summary>
    /// <param name="rate">The share, 0 to 1; a value outside, or no number, is read as the nearest end, a share that is no number as 0.</param>
    /// <param name="eligible">How many rows could be taken.</param>
    /// <param name="least">The least a share above 0 takes.</param>
    /// <returns>The count.</returns>
    public static int Count(double rate, int eligible, int least)
    {
        if (eligible <= 0 || !(rate > 0))
            return 0;

        var share = (int)Math.Min(eligible, Math.Ceiling((decimal)Math.Min(rate, 1) * eligible));
        return Math.Min(eligible, Math.Max(least, share));
    }

    /// <summary>
    /// The rows a sample takes: the <paramref name="count"/> indices of the lowest ranks.
    /// </summary>
    /// <param name="purpose">What the sample is for (<see cref="CONFIRM"/>, <see cref="RECHECK"/>, <see cref="RECHECK_ACCEPTED"/>).</param>
    /// <param name="seed">The run's seed.</param>
    /// <param name="indices">The indices that may be taken; a repeat counts once.</param>
    /// <param name="count">How many to take.</param>
    /// <returns>The indices taken, in order.</returns>
    /// <exception cref="ArgumentNullException">The purpose, the seed or the indices are null.</exception>
    public static IReadOnlyList<int> Select(string purpose, string seed, IEnumerable<int> indices, int count)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(indices);

        var ranked = indices.Distinct().Select(index => (Rank: Digest(purpose, seed, index), Index: index)).ToArray();
        Array.Sort(ranked, Compare);
        var taken = ranked.Take(Math.Max(0, count)).Select(entry => entry.Index).ToArray();
        Array.Sort(taken);
        return taken;
    }

    /// <summary>A row's rank in a sample: the SHA-256 of the encoding, as 64 lower-case hexadecimal digits.</summary>
    /// <param name="purpose">What the sample is for.</param>
    /// <param name="seed">The run's seed.</param>
    /// <param name="index">The row's index.</param>
    /// <returns>The rank.</returns>
    /// <exception cref="ArgumentNullException">The purpose or the seed is null.</exception>
    public static string Rank(string purpose, string seed, int index)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        ArgumentNullException.ThrowIfNull(seed);

        var (high, low) = Digest(purpose, seed, index);
        return $"{high:x32}{low:x32}";
    }

    #endregion

    #region Tools

    /// <summary>A rank as two numbers: a sample of a million rows holds 32 bytes of each and no text.</summary>
    private static (UInt128 High, UInt128 Low) Digest(string purpose, string seed, int index)
    {
        var bytes = new byte[1 + 2 * sizeof(int) + Encoding.UTF8.GetByteCount(purpose) + Encoding.UTF8.GetByteCount(seed) + sizeof(long)];
        bytes[0] = VERSION;
        var at = Text(bytes, Text(bytes, 1, purpose), seed);
        BinaryPrimitives.WriteInt64BigEndian(bytes.AsSpan(at), index);

        Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(bytes, digest);
        return (BinaryPrimitives.ReadUInt128BigEndian(digest), BinaryPrimitives.ReadUInt128BigEndian(digest[16..]));
    }

    private static int Text(byte[] bytes, int at, string text)
    {
        var length = Encoding.UTF8.GetBytes(text, bytes.AsSpan(at + sizeof(int)));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(at), length);
        return at + sizeof(int) + length;
    }

    private static int Compare(((UInt128 High, UInt128 Low) Rank, int Index) one, ((UInt128 High, UInt128 Low) Rank, int Index) other)
    {
        var order = one.Rank.CompareTo(other.Rank);
        return order != 0 ? order : one.Index.CompareTo(other.Index);
    }

    #endregion
}
