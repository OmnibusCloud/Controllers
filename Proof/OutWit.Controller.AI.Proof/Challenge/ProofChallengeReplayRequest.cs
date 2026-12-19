using System.Diagnostics;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// What the elaboration and the export of a <c>replay</c> challenge are given: the modules in their order, the options
/// and the thread stack, the theorems and the axiom policy the export carries, the Lean version and build its first
/// line must name, the folder, and the caps.
/// </summary>
internal sealed class ProofChallengeReplayRequest
{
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

    #endregion

    #region Properties

    /// <summary>The modules, in elaboration order.</summary>
    public required IReadOnlyList<ProofChallengeModuleData> Modules { get; init; }

    /// <summary>The Lean options, each given as <c>-D name=value</c>.</summary>
    public IReadOnlyList<ProofChallengeOptionData> Options { get; init; } = [];

    /// <summary>Lean's thread stack in KB; null: Lean's own.</summary>
    public long? ThreadStackKb { get; init; }

    /// <summary>The main theorems.</summary>
    public required IReadOnlyList<string> Theorems { get; init; }

    /// <summary>The axiom policy: the export carries its axioms.</summary>
    public required ProofConfirmPolicy Policy { get; init; }

    /// <summary>The Lean version the export's first line must name.</summary>
    public required string Lean { get; init; }

    /// <summary>The Lean build the export's first line must name.</summary>
    public required string LeanGithash { get; init; }

    /// <summary>The folder the modules are written to and elaborated in; the export is written there.</summary>
    public required string Folder { get; init; }

    /// <summary>The memory cap of each process's tree, in bytes; 0: none.</summary>
    public long MemoryCap { get; init; }

    /// <summary>The wall-clock cap of the whole copy, from when the request was made.</summary>
    public required TimeSpan WallCap { get; init; }

    /// <summary>
    /// What the machine puts around a program's tree, as its probe found it: on Linux the programs run in our bubblewrap
    /// inside the user's systemd scope where it has them, as the compiled form's do. Null: as the process runner runs
    /// them (Windows, macOS, a test).
    /// </summary>
    public ProofReplayMeans? Means { get; init; }

    /// <summary>The program that elaborates a module in the place of the toolchain's <c>lean</c>, by its full path; empty: <c>lean</c> (a node). A test's stand-in.</summary>
    public string Elaborator { get; init; } = "";

    /// <summary>The arguments the program in <c>lean</c>'s place is started with, before <c>lean</c>'s own.</summary>
    public IReadOnlyList<string> ElaboratorArguments { get; init; } = [];

    #endregion
}
