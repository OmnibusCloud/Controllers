namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// One program to run under the controller's caps: what to start, where, with which environment,
/// and the bounds of its time, its memory and what it may say.
/// </summary>
internal sealed class ProofProcessRequest
{
    #region Constants

    /// <summary>The longest line of standard output read as a line, in bytes: a longer one is counted, not read.</summary>
    public const int DEFAULT_LINE_CAP = 4 << 20;

    /// <summary>The most standard output read, in bytes: what follows is drained and counted, not read.</summary>
    public const long DEFAULT_OUTPUT_CAP = 64L << 20;

    /// <summary>How much of the end of standard error is kept, in characters.</summary>
    public const int DEFAULT_ERROR_TAIL = 4096;

    #endregion

    #region Properties

    /// <summary>The program, by its full path.</summary>
    public required string Program { get; init; }

    /// <summary>The arguments, each passed as it is.</summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>The folder the program runs in.</summary>
    public required string Folder { get; init; }

    /// <summary>
    /// The whole environment of the program: nothing of the caller's own environment is passed
    /// on, only these variables.
    /// </summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>();

    /// <summary>The wall-clock cap: when it passes, the whole process tree is ended. From the start, or with a <see cref="SilenceCap"/> from the first output.</summary>
    public required TimeSpan WallCap { get; init; }

    /// <summary>
    /// The cap of the program's silence, for a program that says when it begins what <see cref="WallCap"/> is for: until
    /// its first output this cap holds in place of that one, which then counts from that output. A program that has
    /// written nothing when it passes is ended with its tree (<see cref="ProofProcessEnding.Silent"/>). Null: the wall-clock
    /// cap counts from the start.
    /// </summary>
    public TimeSpan? SilenceCap { get; init; }

    /// <summary>
    /// The memory cap of the whole process tree, in bytes; 0: none. On Windows it is the commit
    /// of the tree, held by its Job Object; on Linux and macOS the resident memory of the
    /// process group, sampled, or what the run's meter measures (<see cref="Meter"/>).
    /// </summary>
    public long MemoryCap { get; init; }

    /// <summary>How often the memory of the tree is sampled.</summary>
    public TimeSpan SampleEvery { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>The longest line of standard output read as a line, in bytes.</summary>
    public int LineCap { get; init; } = DEFAULT_LINE_CAP;

    /// <summary>The most standard output read, in bytes.</summary>
    public long OutputCap { get; init; } = DEFAULT_OUTPUT_CAP;

    /// <summary>How much of the end of standard error is kept, in characters.</summary>
    public int ErrorTail { get; init; } = DEFAULT_ERROR_TAIL;

    /// <summary>
    /// Whether the program's standard input is a pipe the caller writes
    /// (<see cref="ProofProcessTree.Input"/>): a program that takes one request after another. Otherwise
    /// it reads nothing: an input closed at once on Windows, the null device on Linux and macOS.
    /// </summary>
    public bool Input { get; init; }

    /// <summary>
    /// What measures the tree in place of the tree itself, and keeps the record of a cap of the
    /// platform's (a systemd scope, the machine's free commit); null: the tree measures itself.
    /// </summary>
    public IProofProcessMeter? Meter { get; init; }

    /// <summary>What hears the samples of the tree's memory and the program's first output while it runs; null: nothing.</summary>
    public IProofProcessWatcher? Watcher { get; init; }

    #endregion
}
