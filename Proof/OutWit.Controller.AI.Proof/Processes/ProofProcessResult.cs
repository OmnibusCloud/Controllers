namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// What a run under the controller's caps came to: how it ended, the program's own exit code or
/// signal, its time, the peak memory of its tree, and how much it said.
/// </summary>
internal sealed class ProofProcessResult
{
    #region Properties

    /// <summary>How the run ended.</summary>
    public required ProofProcessEnding Ending { get; init; }

    /// <summary>
    /// The program's exit code when it ended by itself (on Windows an exception code too, as the
    /// system gives it: 0xC00000FD is -1073741571); null when it was not seen.
    /// </summary>
    public int? ExitCode { get; init; }

    /// <summary>The signal the program died by (Linux, macOS); null when none.</summary>
    public int? Signal { get; init; }

    /// <summary>The wall-clock seconds from the start to the end of the tree.</summary>
    public double Seconds { get; init; }

    /// <summary>The seconds from the start to the program's first output, as the runner saw it; null when it ended before any was seen.</summary>
    public double? SpokeAfter { get; init; }

    /// <summary>
    /// The peak memory of the tree, in bytes: on Windows the peak commit of its Job Object (which
    /// counts a charge the cap refused); on Linux the largest sample of the resident memory of the
    /// process group; on macOS the larger of that and the kernel's account of the program's own
    /// peak resident set. A run whose meter has a measure of its own (a verification's, on macOS the
    /// physical footprint) has the largest sample of that alone.
    /// </summary>
    public long PeakMemory { get; init; }

    /// <summary>The bytes of standard output read.</summary>
    public long OutputBytes { get; init; }

    /// <summary>The bytes of standard output past the output cap, drained and not read.</summary>
    public long OutputDropped { get; init; }

    /// <summary>The end of standard error, as text.</summary>
    public string ErrorTail { get; init; } = "";

    /// <summary>Why the program could not be started; empty when it was.</summary>
    public string StartError { get; init; } = "";

    #endregion
}
