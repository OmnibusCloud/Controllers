using System.Diagnostics;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// What the export of a project's compiled files is given: the revision's Lean that exports, the pinned toolchain
/// with the program of the statement check, the unpacked files, the module and the theorems, the axiom policy, what
/// the export's first line must name, the challenge's export, the folder it works in, and the caps of the copy.
/// </summary>
internal sealed class ProofCompiledExportRequest
{
    #region Constants

    /// <summary>
    /// What the exporter may hold, in bytes, a byte of the compiled form's archive: on the RH/GRH project
    /// <c>leanexport</c>'s tree held 13.40 GB at its peak (13,396,357,120 bytes; 13.9 GiB resident by another
    /// measurement, 4.8 GiB of it its own) for an archive of 935,134,377 bytes, which is 14.3; with a margin, 16.
    /// </summary>
    public const long BYTES_HELD_PER_ARCHIVE_BYTE = 16;

    /// <summary>
    /// The share below which the exporter is counted as any process of the profile (the default share): the files of the
    /// profile and a process's own, 8.7 GiB on Linux (7.1 GiB mapped, 0.6 GiB of its own, 1 GiB of growth). On the
    /// kits the exporter held 3.4-5.1 GB for archives of 28-40 MB: the default share holds them.
    /// </summary>
    public const long DEFAULT_SHARE = 9_341_553_459;

    #endregion

    #region Fields

    private readonly Stopwatch m_clock = Stopwatch.StartNew();

    #endregion

    #region Functions

    /// <summary>The time left of the copy's wall-clock cap.</summary>
    /// <returns>The time; zero or less when it is spent.</returns>
    public TimeSpan Left()
    {
        return WallCap - m_clock.Elapsed;
    }

    /// <summary>
    /// The share of the machine the exporter asks for, from the archive's bytes: 0, the default share of a process of the
    /// profile, while <see cref="BYTES_HELD_PER_ARCHIVE_BYTE"/> times the archive is no more than
    /// <see cref="DEFAULT_SHARE"/>; that product otherwise, so that it is never below the default.
    /// </summary>
    /// <param name="archiveBytes">The bytes of the compiled form's archive.</param>
    /// <returns>The bytes to ask for; 0: the default share.</returns>
    public static long ShareOf(long archiveBytes)
    {
        if (archiveBytes <= 0 || archiveBytes > long.MaxValue / BYTES_HELD_PER_ARCHIVE_BYTE)
            return archiveBytes <= 0 ? 0 : long.MaxValue;

        var held = archiveBytes * BYTES_HELD_PER_ARCHIVE_BYTE;
        return held <= DEFAULT_SHARE ? 0 : held;
    }

    #endregion

    #region Properties

    /// <summary>The revision's Lean: its toolchain, whose exporter runs, and its library's folders.</summary>
    public required ProofLeanSetup Revision { get; init; }

    /// <summary>The pinned toolchain, with the program of the statement check in the place of its comparator.</summary>
    public required ProofLeanSetup Checker { get; init; }

    /// <summary>The folder of the project's compiled files, as the archive was unpacked into it.</summary>
    public required string Files { get; init; }

    /// <summary>The folder the copy works in: the export is written there.</summary>
    public required string Folder { get; init; }

    /// <summary>The module whose environment holds the main theorems.</summary>
    public required string SolutionModule { get; init; }

    /// <summary>The main theorems, by their full names, in the manifest's order.</summary>
    public required IReadOnlyList<string> Theorems { get; init; }

    /// <summary>The axiom policy: the export carries its axioms, and the statement check judges by it.</summary>
    public required ProofConfirmPolicy Policy { get; init; }

    /// <summary>The Lean version the export's first line must name.</summary>
    public required string Lean { get; init; }

    /// <summary>The Lean build's commit the export's first line must name.</summary>
    public required string LeanGithash { get; init; }

    /// <summary>The challenge's export, as a file, held to its record before.</summary>
    public required string Challenge { get; init; }

    /// <summary>Its size, in bytes.</summary>
    public required long ChallengeBytes { get; init; }

    /// <summary>The memory cap of each process's tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>What the machine puts around a program's tree, as the probe found it; null: nothing (a test's stand-in).</summary>
    public ProofReplayMeans? Means { get; init; }

    /// <summary>The bytes of the compiled form's archive, which the exporter's share is sized from.</summary>
    public long ArchiveBytes { get; init; }

    /// <summary>The share of the machine the exporter asks for (<see cref="ShareOf"/>).</summary>
    public long Share => ShareOf(ArchiveBytes);

    /// <summary>The wall-clock cap of the whole copy, from when the request was made.</summary>
    public required TimeSpan WallCap { get; init; }

    #endregion
}
