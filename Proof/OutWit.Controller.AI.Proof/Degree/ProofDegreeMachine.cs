namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// The figures of a machine that the degree of <c>check</c> is decided by: its system, its cores,
/// its memory in all and available now, and on Windows its commit limit and what is charged
/// against it now. They say nothing that tells two machines apart beyond their sizes.
/// </summary>
internal sealed class ProofDegreeMachine
{
    #region Functions

    /// <summary>
    /// The figures of the machine this runs on, read from the system. A figure the system does
    /// not give is 0, and the degree is then 0 with its reason; nothing throws.
    /// </summary>
    /// <returns>The figures.</returns>
    public static ProofDegreeMachine Current()
    {
        return ProofDegreeMachineReader.Read();
    }

    #endregion

    #region Properties

    /// <summary>The system the machine runs.</summary>
    public required ProofDegreePlatform Platform { get; init; }

    /// <summary>The cores the system schedules on (logical processors).</summary>
    public required int Cores { get; init; }

    /// <summary>The machine's memory in all, in bytes.</summary>
    public required long TotalMemory { get; init; }

    /// <summary>
    /// The memory available now, in bytes: on Linux what the kernel counts as available (free,
    /// and the caches it can reclaim, the profile's files among them when they are cached); on
    /// macOS the free, inactive, speculative and purgeable pages; on Windows the physical memory
    /// available.
    /// </summary>
    public required long AvailableMemory { get; init; }

    /// <summary>On Windows, the commit limit (the memory and the page files), in bytes; 0 elsewhere.</summary>
    public long CommitLimit { get; init; }

    /// <summary>On Windows, the commit charged now, in bytes; 0 elsewhere.</summary>
    public long CommitCharge { get; init; }

    /// <summary>
    /// On Windows, how far the page files may still grow, in bytes, and with them the commit limit
    /// (<see cref="ProofDegreePageFiles.Growth"/>); 0 elsewhere, and where no page file may grow.
    /// </summary>
    public long PageFileGrowth { get; init; }

    #endregion
}
