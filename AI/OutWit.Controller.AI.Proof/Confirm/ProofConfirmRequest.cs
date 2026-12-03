namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// One confirmation: a candidate's export judged against its challenge's export under one axiom
/// policy, by the toolchain's comparator. It names the theorem, the challenge key the item was
/// checked under, the policy, both exports with what their records say, the key the challenge's
/// export was made for, the folder it works in, and the bounds of the run.
/// </summary>
internal sealed class ProofConfirmRequest
{
    #region Constants

    /// <summary>
    /// The wall-clock cap of a confirmation: far above the 5-14 s the comparator takes on the
    /// exports of single theorems, the largest of them a quarter of a gigabyte.
    /// </summary>
    public static readonly TimeSpan DEFAULT_WALL_CAP = TimeSpan.FromMinutes(10);

    /// <summary>The least share of the machine a comparator is counted with: 1.1 GiB, above the most it held on the golden set (1,017 MiB, for exports of a quarter of a gigabyte).</summary>
    public const long LEAST_SHARE = 1_181_116_006;

    /// <summary>The least memory cap of a comparator's process tree: 2 GiB.</summary>
    public const long LEAST_CAP = 2L << 30;

    /// <summary>What a comparator may hold for a byte of the two exports it reads: 2.45 GiB for a billion bytes, a tenth above the largest measured.</summary>
    private const double BYTES_HELD = 2.45 * (1L << 30) / 1e9;

    #endregion

    #region Functions

    /// <summary>What a comparator is counted with in the admission, by the sizes of the exports it reads.</summary>
    /// <param name="bytes">The bytes of both exports.</param>
    /// <returns>The share, in bytes.</returns>
    public static long ShareOf(long bytes)
    {
        return Math.Max(LEAST_SHARE, (long)(Math.Max(0, bytes) * BYTES_HELD));
    }

    /// <summary>The memory cap of a comparator's process tree, by the sizes of the exports it reads.</summary>
    /// <param name="bytes">The bytes of both exports.</param>
    /// <returns>The cap, in bytes.</returns>
    public static long CapOf(long bytes)
    {
        return Math.Max(LEAST_CAP, (long)(Math.Max(0, bytes) * BYTES_HELD));
    }

    #endregion

    #region Properties

    /// <summary>The confirmation's own folder: the comparator's configuration is written there, and it runs there with it as its home.</summary>
    public required string Folder { get; init; }

    /// <summary>The theorem, by its full name: the challenge's.</summary>
    public required string Theorem { get; init; }

    /// <summary>The challenge key the item was checked under.</summary>
    public required string ChallengeKey { get; init; }

    /// <summary>The axiom policy the candidate is judged under.</summary>
    public ProofConfirmPolicy Policy { get; init; } = ProofConfirmPolicy.STANDARD;

    /// <summary>The candidate's export, with the SHA-256 and the size its row states.</summary>
    public required ProofConfirmExport Solution { get; init; }

    /// <summary>The challenge's export, with the SHA-256 and the size its maker stated.</summary>
    public required ProofConfirmExport Challenge { get; init; }

    /// <summary>
    /// The key the challenge's export was made for (<see cref="ProofConfirmPolicy.ChallengeExportKey"/>):
    /// it must be the key of this challenge under this policy.
    /// </summary>
    public required string ChallengeExportKey { get; init; }

    /// <summary>The Lean version the candidate's export must name on its first line; null: not held to one.</summary>
    public string? Lean { get; init; }

    /// <summary>The wall-clock cap of the comparator's process tree.</summary>
    public TimeSpan WallCap { get; init; } = DEFAULT_WALL_CAP;

    /// <summary>The memory cap of the comparator's process tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>The share of the machine the comparator takes: by the exports' sizes, never a profile's.</summary>
    public long Share => ShareOf(Solution.Bytes + Challenge.Bytes);

    /// <summary>The confirmation key: the challenge key, the candidate export's SHA-256 as its row states it, the policy and the verifier.</summary>
    public string Key => Policy.ConfirmationKey(ChallengeKey, Solution.Sha256);

    #endregion
}
