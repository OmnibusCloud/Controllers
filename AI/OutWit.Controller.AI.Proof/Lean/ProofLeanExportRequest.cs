namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// What to export with the toolchain's exporter: a compiled module in a folder, the constants to
/// export from it with everything they rest on, the theorem the export must declare, and the
/// bounds of the run.
/// </summary>
internal sealed class ProofLeanExportRequest
{
    #region Constants

    /// <summary>The file the export is written to, in the module's folder, when none is named.</summary>
    public const string DEFAULT_FILE = "export.ndjson";

    /// <summary>The most bytes of an export of one declaration: 1 GiB, far above the 68 MB of the largest golden item.</summary>
    public const long DEFAULT_CAP = 1L << 30;

    /// <summary>
    /// The wall-clock cap of the exporter: far above its 3-6 s on Linux and Windows (an import of
    /// the profile and the dump) and the minutes of a Mac that holds the profile only by paging.
    /// </summary>
    public static readonly TimeSpan DEFAULT_WALL_CAP = TimeSpan.FromMinutes(10);

    #endregion

    #region Properties

    /// <summary>The folder that holds the compiled module; the exporter runs there, with it on its search path behind the profile.</summary>
    public required string Folder { get; init; }

    /// <summary>The module's name, as Lean imports it.</summary>
    public required string Module { get; init; }

    /// <summary>The constants to export, in order, each with everything it rests on.</summary>
    public required IReadOnlyList<string> Targets { get; init; }

    /// <summary>The theorem the export must declare as a theorem, by its full name.</summary>
    public required string Theorem { get; init; }

    /// <summary>The Lean version the export's meta line must name; null: not held to anything.</summary>
    public string? Lean { get; init; }

    /// <summary>The theorems the export must declare as theorems; empty: <see cref="Theorem"/> alone.</summary>
    public IReadOnlyList<string> Theorems { get; init; } = [];

    /// <summary>The Lean build the export's meta line must name; null: not held to anything.</summary>
    public string? LeanGithash { get; init; }

    /// <summary>The file the export is written to, in the folder.</summary>
    public string File { get; init; } = DEFAULT_FILE;

    /// <summary>The most bytes the export may have; past it there is no export.</summary>
    public long Cap { get; init; } = DEFAULT_CAP;

    /// <summary>The wall-clock cap of the exporter.</summary>
    public TimeSpan WallCap { get; init; } = DEFAULT_WALL_CAP;

    /// <summary>The memory cap of the exporter's process tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>The share of the machine the exporter takes, in bytes; 0: that of a process of the profile, which a module that imports it needs.</summary>
    public long Share { get; init; }

    #endregion
}
