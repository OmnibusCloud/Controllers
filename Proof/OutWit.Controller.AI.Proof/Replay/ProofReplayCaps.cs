using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// The caps of a verification of the full stage, by the rule the capabilities document states: the
/// memory of the whole process tree a tenth above the largest share of memory a gigabyte of export
/// that was measured, with a floor for small exports; five minutes, and a quarter of an hour a
/// gigabyte of the solution's export; and the ceilings no cap passes. A gigabyte is 10^9 bytes of
/// the export as decompressed. On Windows the memory cap holds the tree's commit, and a node keeps
/// a floor of the machine's commit free beside it.
/// <para>
/// The host computes the caps of a run from the artifacts' verified sizes, or takes a job's own;
/// a node holds what a package states to the ceilings, and runs under it.
/// </para>
/// </summary>
internal static class ProofReplayCaps
{
    #region Constants

    /// <summary>A gibibyte.</summary>
    public const long GIBIBYTE = 1L << 30;

    /// <summary>The least memory cap of <c>compare</c>: 3 GiB.</summary>
    public const long COMPARE_FLOOR = 3 * GIBIBYTE;

    /// <summary><c>compare</c>'s memory for a gigabyte of the two exports it reads: 2.45 GiB, rounded up.</summary>
    public const long COMPARE_BYTES_PER_GB = 2_630_667_469;

    /// <summary>The least memory cap of <c>kernel</c>: 1.5 GiB.</summary>
    public const long KERNEL_FLOOR = 3 * GIBIBYTE / 2;

    /// <summary>
    /// <c>kernel</c>'s memory for a gigabyte of the export it reads: 2.84 GiB, rounded up. nanoda takes the
    /// most on macOS: 2.58 GiB a gigabyte, against 2.1 of commit on Windows and 1.6 on Linux.
    /// </summary>
    public const long KERNEL_BYTES_PER_GB = 3_049_426_781;

    /// <summary>The wall cap's base: five minutes.</summary>
    public const long WALL_BASE_SECONDS = 300;

    /// <summary>The wall cap for a gigabyte of the solution's export: a quarter of an hour.</summary>
    public const long WALL_PER_GB_SECONDS = 900;

    /// <summary>The ceiling of a memory cap: the greatest an option may name, 24 GiB.</summary>
    public const long MEMORY_CEILING = (long)ProofReplayOptionsRules.MAX_MEMORY_CAP_MB << 20;

    /// <summary>The ceiling of a wall cap: the greatest an option may name, eight hours.</summary>
    public const long WALL_CEILING_SECONDS = ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES * 60L;

    /// <summary>The commit a Windows machine keeps free beside a verification: 8 GiB.</summary>
    public const long WINDOWS_FREE_COMMIT_FLOOR = 8 * GIBIBYTE;

    private const double GIGABYTE = 1e9;

    #endregion

    #region Functions

    /// <summary>
    /// The caps of one verification by the rule.
    /// </summary>
    /// <param name="verification"><c>compare</c> or <c>kernel</c>.</param>
    /// <param name="exportBytes">The solution's export, decompressed.</param>
    /// <param name="challengeBytes">The challenge's export (read by <c>compare</c> only).</param>
    /// <returns>The caps, which may pass the ceilings: a cap past one is the host's refusal, never cut down.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The verification is another word, or a size is negative.</exception>
    public static ProofCapsData Of(string verification, long exportBytes, long challengeBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exportBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(challengeBytes);

        var memory = verification switch
        {
            ProofResultWords.COMPARE => Math.Max(COMPARE_FLOOR, Scaled(exportBytes + challengeBytes, COMPARE_BYTES_PER_GB)),
            ProofResultWords.KERNEL => Math.Max(KERNEL_FLOOR, Scaled(exportBytes, KERNEL_BYTES_PER_GB)),
            _ => throw new ArgumentOutOfRangeException(nameof(verification), verification, "A verification of the full stage is compare or kernel.")
        };

        return new ProofCapsData { MemoryBytes = memory, WallSeconds = WALL_BASE_SECONDS + Scaled(exportBytes, WALL_PER_GB_SECONDS) };
    }

    /// <summary>Whether caps are within the ceilings, and above nothing.</summary>
    /// <param name="caps">The caps.</param>
    /// <returns>True when both are positive and neither passes its ceiling.</returns>
    public static bool InRange(ProofCapsData? caps)
    {
        return caps is { MemoryBytes: > 0 and <= MEMORY_CEILING, WallSeconds: > 0 and <= WALL_CEILING_SECONDS };
    }

    #endregion

    #region Tools

    /// <summary>A figure for a gigabyte, for so many bytes, rounded up.</summary>
    private static long Scaled(long bytes, long perGigabyte)
    {
        return (long)Math.Ceiling(bytes / GIGABYTE * perGigabyte);
    }

    #endregion
}
