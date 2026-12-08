using System.Diagnostics;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// One package of the compiled form at work on a node: the package and its inputs, the Lean of its revision and
/// the pinned toolchain with the program of the statement check, the project's unpacked files, the package's
/// folder, the caps it runs under, what its steps cost so far, and the share's picture.
/// </summary>
internal sealed class ProofCompiledRun
{
    #region Fields

    private readonly Stopwatch m_clock = Stopwatch.StartNew();

    #endregion

    #region Functions

    /// <summary>The time left of the copy's wall-clock cap, the unpacking's time spent.</summary>
    /// <returns>The time; zero or less when it is spent.</returns>
    public TimeSpan Left()
    {
        return WallCap - m_clock.Elapsed;
    }

    #endregion

    #region Properties

    /// <summary>The package.</summary>
    public required ProofCompiledPackageData Package { get; init; }

    /// <summary>Its inputs, fetched and held.</summary>
    public required ProofCompiledInputs Inputs { get; init; }

    /// <summary>The revision's Lean: its toolchain and its library's folders.</summary>
    public required ProofLeanSetup Revision { get; init; }

    /// <summary>The pinned toolchain, with the program of the statement check in the place of its comparator.</summary>
    public required ProofLeanSetup Checker { get; init; }

    /// <summary>The folder of the project's unpacked files.</summary>
    public required string Files { get; init; }

    /// <summary>The package's own folder.</summary>
    public required string Folder { get; init; }

    /// <summary>The memory cap of each process's tree, in bytes; 0: none.</summary>
    public required long MemoryCap { get; init; }

    /// <summary>The wall-clock cap of the copy's work, from when its inputs were fetched and its profile made ready.</summary>
    public required TimeSpan WallCap { get; init; }

    /// <summary>What the steps cost so far, in order.</summary>
    public required List<ProofCompiledStepData> Steps { get; init; }

    /// <summary>The share's picture.</summary>
    public ProofNodeProgress? Progress { get; init; }

    /// <summary>What the machine puts around a program's tree, as the probe found it (Linux); null elsewhere.</summary>
    public ProofReplayMeans? Means { get; init; }

    #endregion
}
