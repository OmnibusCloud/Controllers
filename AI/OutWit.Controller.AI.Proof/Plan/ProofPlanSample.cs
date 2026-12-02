using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The seeded sample of a plan: how many rows a share of them is, and which. Each row is ranked by
/// the SHA-256 of a canonical encoding of the sample's purpose, the job's id and the row's index
/// (a version byte, then each text as its length in four bytes and its UTF-8 bytes, then the index
/// in eight bytes, high byte first), and the rows of the lowest ranks are taken. So the same job
/// samples the same rows wherever and whenever the plan is made, another job samples others, and the
/// confirmations' sample and the re-checks' are drawn apart.
/// </summary>
internal static class ProofPlanSample
{
    #region Constants

    /// <summary>The purpose of the sample of accepted rows confirmed under <c>confirm: sample</c>.</summary>
    public const string CONFIRM = "proof.plan.confirm";

    /// <summary>The purpose of the sample of settled non-accepted rows checked again.</summary>
    public const string RECHECK = "proof.plan.recheck";

    private const byte VERSION = 1;

    #endregion

    #region Functions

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
    /// <param name="purpose">What the sample is for (<see cref="CONFIRM"/>, <see cref="RECHECK"/>).</param>
    /// <param name="jobId">The job's id.</param>
    /// <param name="indices">The indices that may be taken; a repeat counts once.</param>
    /// <param name="count">How many to take.</param>
    /// <returns>The indices taken, in order.</returns>
    /// <exception cref="ArgumentNullException">The purpose, the id or the indices are null.</exception>
    public static IReadOnlyList<int> Select(string purpose, string jobId, IEnumerable<int> indices, int count)
    {
        ArgumentNullException.ThrowIfNull(purpose);
        ArgumentNullException.ThrowIfNull(jobId);
        ArgumentNullException.ThrowIfNull(indices);

        return [.. indices.Distinct()
            .Select(index => (Index: index, Rank: Rank(purpose, jobId, index)))
            .OrderBy(entry => entry.Rank, StringComparer.Ordinal)
            .ThenBy(entry => entry.Index)
            .Take(Math.Max(0, count))
            .Select(entry => entry.Index)
            .Order()];
    }

    /// <summary>A row's rank in a sample: the SHA-256 of the encoding, as 64 lower-case hexadecimal digits.</summary>
    /// <param name="purpose">What the sample is for.</param>
    /// <param name="jobId">The job's id.</param>
    /// <param name="index">The row's index.</param>
    /// <returns>The rank.</returns>
    public static string Rank(string purpose, string jobId, int index)
    {
        using var bytes = new MemoryStream();
        bytes.WriteByte(VERSION);
        Text(bytes, purpose);
        Text(bytes, jobId);
        Span<byte> number = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(number, index);
        bytes.Write(number);
        return Convert.ToHexStringLower(SHA256.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)));
    }

    #endregion

    #region Tools

    private static void Text(MemoryStream bytes, string text)
    {
        var utf8 = Encoding.UTF8.GetBytes(text);
        Span<byte> length = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(length, utf8.Length);
        bytes.Write(length);
        bytes.Write(utf8);
    }

    #endregion
}
