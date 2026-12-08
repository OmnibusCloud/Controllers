namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// What the replay of one module came to: how its <c>leanchecker</c> process ended, what that means, and what it
/// cost. A plain internal type.
/// </summary>
internal sealed class ProofModuleReplay
{
    #region Properties

    /// <summary>The module, as Lean names it.</summary>
    public required string Module { get; init; }

    /// <summary>How the process ended, classified.</summary>
    public required string Execution { get; init; }

    /// <summary>What it came to: <c>accepted</c>, <c>kernel_rejected</c>, or <c>undetermined</c>.</summary>
    public required string Outcome { get; init; }

    /// <summary><c>load_error</c> when Lean could not load a compiled file; empty otherwise.</summary>
    public string Refusal { get; init; } = "";

    /// <summary>The program's message of a rejection, a refusal or a crash, normalised; empty when it accepted.</summary>
    public string Message { get; init; } = "";

    /// <summary>The exit code; null when the process did not exit by itself, or never ran.</summary>
    public int? ExitCode { get; init; }

    /// <summary>The signal it died by; null when none.</summary>
    public int? Signal { get; init; }

    /// <summary>The wall-clock seconds of its tree; null when it never ran.</summary>
    public double? Seconds { get; init; }

    /// <summary>The peak memory of its tree, as the platform measures it; null when it never ran.</summary>
    public long? PeakMemory { get; init; }

    /// <summary>Whether the module was replayed under a name of its own because others' names begin with its own.</summary>
    public bool Aliased { get; init; }

    /// <summary>The sandbox the process ran in: <c>bwrap</c> or <c>none</c>; empty when none started.</summary>
    public string Sandbox { get; init; } = "";

    #endregion
}
