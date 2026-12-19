using System.Diagnostics;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// What a batch of module replays is given: the revision's Lean, the project's unpacked files, the modules, the
/// folder it works in, the caps of each process, the wall-clock cap of the whole batch, and how many processes run at
/// once at most.
/// </summary>
internal sealed class ProofCompiledReplayRequest
{
    #region Fields

    private readonly Stopwatch m_clock = Stopwatch.StartNew();

    #endregion

    #region Functions

    /// <summary>The time left of the batch's wall-clock cap.</summary>
    /// <returns>The time; zero or less when it is spent.</returns>
    public TimeSpan Left()
    {
        return WallCap - m_clock.Elapsed;
    }

    #endregion

    #region Properties

    /// <summary>The revision's Lean: its toolchain and its library's folders.</summary>
    public required ProofLeanSetup Revision { get; init; }

    /// <summary>The folder of the project's compiled files, as the archive was unpacked into it.</summary>
    public required string Files { get; init; }

    /// <summary>The modules to replay, each once.</summary>
    public required IReadOnlyList<string> Modules { get; init; }

    /// <summary>The folder the batch works in: a folder of its own for each process.</summary>
    public required string Folder { get; init; }

    /// <summary>The memory cap of each process's tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>The wall-clock cap of the whole batch, from when the request was made.</summary>
    public required TimeSpan WallCap { get; init; }

    /// <summary>What the machine puts around a program's tree, as the probe found it; null: nothing (a test's stand-in).</summary>
    public ProofReplayMeans? Means { get; init; }

    /// <summary>How many processes run at once at most.</summary>
    public int Places { get; init; } = 1;

    #endregion
}
