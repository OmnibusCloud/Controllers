namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// The kind of system a machine runs, as the degree of <c>check</c> reads its memory: each holds
/// the profile in its own way.
/// </summary>
internal enum ProofDegreePlatform
{
    /// <summary>Linux: the profile's files are mapped once for every process; a process takes little of its own.</summary>
    Linux,

    /// <summary>Windows: every process is charged the whole mapping of the profile's files in commit.</summary>
    Windows,

    /// <summary>macOS: as Linux, but below 16 GB the profile is held only by paging.</summary>
    MacOS
}
