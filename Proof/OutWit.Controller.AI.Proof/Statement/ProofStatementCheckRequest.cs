using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Statement;

/// <summary>
/// One statement check without kernels: an export a node made from compiled files judged against the challenge's
/// export, by the comparator's own statement check and axiom audit, under one axiom policy. It names the theorems,
/// the policy, both exports, the folder it works in, and the bounds of the run.
/// </summary>
internal sealed class ProofStatementCheckRequest
{
    #region Constants

    /// <summary>The least share of the machine a check is counted with: the most it held on a kit (0.91 GiB) and a tenth more.</summary>
    public const long LEAST_SHARE = 1_073_741_824;

    /// <summary>
    /// What a check may hold for a byte of the two exports it reads: it parses both, and once more the solution's
    /// when it lists the axioms (7.7 GiB for the 5.5 GB of the RH/GRH project's exports; 0.9 GiB for a kit's 0.6 GB),
    /// with a tenth more.
    /// </summary>
    private const double BYTES_HELD = 1.6 * (1L << 30) / 1e9;

    #endregion

    #region Functions

    /// <summary>What a check is counted with in the admission, and the least cap of its tree, by the sizes of the exports it reads.</summary>
    /// <param name="bytes">The bytes of both exports.</param>
    /// <returns>The bytes.</returns>
    public static long ShareOf(long bytes)
    {
        return Math.Max(LEAST_SHARE, (long)(Math.Max(0, bytes) * BYTES_HELD));
    }

    #endregion

    #region Properties

    /// <summary>The check's own folder: the comparator's configuration is written there, and it runs there with it as its home.</summary>
    public required string Folder { get; init; }

    /// <summary>The main theorems, by their full names: the challenge's.</summary>
    public required IReadOnlyList<string> Theorems { get; init; }

    /// <summary>The axiom policy the export is judged under.</summary>
    public ProofConfirmPolicy Policy { get; init; } = ProofConfirmPolicy.STANDARD;

    /// <summary>The export the node made, as a file.</summary>
    public required string Solution { get; init; }

    /// <summary>Its size, in bytes.</summary>
    public required long SolutionBytes { get; init; }

    /// <summary>The challenge's export, as a file, held to its record before.</summary>
    public required string Challenge { get; init; }

    /// <summary>Its size, in bytes.</summary>
    public required long ChallengeBytes { get; init; }

    /// <summary>The wall-clock cap of the check's process tree.</summary>
    public required TimeSpan WallCap { get; init; }

    /// <summary>The memory cap of the check's process tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>The share of the machine the check takes: by the exports' sizes, never a profile's.</summary>
    public long Share => ShareOf(SolutionBytes + ChallengeBytes);

    /// <summary>What the machine puts around a program's tree, as the probe found it; null: nothing (a test's stand-in).</summary>
    public ProofReplayMeans? Means { get; init; }

    #endregion
}
