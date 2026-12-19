namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// A program started so that the controller holds its whole process tree: whatever the program
/// starts belongs to the tree, a kill ends all of it, and the tree's memory can be read. On
/// Windows the tree is a Job Object that kills on close; on Linux and macOS it is the process
/// group the program leads, started as such.
/// </summary>
internal abstract class ProofProcessTree : IDisposable
{
    #region Functions

    /// <summary>
    /// Starts a program as the leader of a tree of its own.
    /// </summary>
    /// <param name="request">What to start.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ProofProcessStartException">The program could not be started, or its tree could not be held.</exception>
    public static ProofProcessTree Start(ProofProcessRequest request)
    {
        return OperatingSystem.IsWindows() ? ProofProcessTreeWindows.Start(request) : ProofProcessTreePosix.Start(request);
    }

    /// <summary>
    /// Whether the program has ended; when it has, its exit is recorded. Never blocks.
    /// </summary>
    /// <returns>True when the program has ended.</returns>
    public abstract bool HasExited();

    /// <summary>The memory of the whole tree now, in bytes, as the platform measures it; 0 when unknown.</summary>
    /// <returns>The memory.</returns>
    public abstract long SampleMemory();

    /// <summary>
    /// The memory the program alone holds now, in bytes: on Windows its private commit, on Linux
    /// its anonymous resident memory, on macOS its physical footprint; 0 when unknown or when it
    /// has ended. Pages of files that other processes map too are not in it, so it says what a
    /// long-lived program has grown by, whatever the files it maps.
    /// </summary>
    /// <returns>The memory.</returns>
    public abstract long SamplePrivate();

    /// <summary>Ends every process of the tree that still runs. Never throws.</summary>
    public abstract void Kill();

    /// <summary>Releases what the tree holds; a tree whose program still runs is killed first.</summary>
    public abstract void Dispose();

    #endregion

    #region Properties

    /// <summary>The program's standard output.</summary>
    public abstract Stream Output { get; }

    /// <summary>The program's standard error.</summary>
    public abstract Stream Errors { get; }

    /// <summary>The program's standard input when the request asked for one (<see cref="ProofProcessRequest.Input"/>); null otherwise.</summary>
    public abstract Stream? Input { get; }

    /// <summary>The program's process number.</summary>
    public abstract int Id { get; }

    /// <summary>The exit code, once the program ended by itself; null before, or when it died by a signal.</summary>
    public abstract int? ExitCode { get; }

    /// <summary>The signal the program died by (Linux, macOS); null when none.</summary>
    public abstract int? Signal { get; }

    /// <summary>Whether the platform itself stopped the tree at its memory cap (the Job Object on Windows).</summary>
    public abstract bool MemoryCapActed { get; }

    /// <summary>The peak memory of the tree the platform kept, in bytes; 0 when it keeps none.</summary>
    public abstract long PeakMemory { get; }

    #endregion
}
