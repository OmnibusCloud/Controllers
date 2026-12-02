namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The Lean a node runs an item with: the toolchain's root folder and the folders Lean searches
/// for compiled modules (the profile's library, and the controller's own module). The toolchain
/// finds its own core library by itself. For the pool: the read-eval-print loop built against
/// the toolchain, which a pooled process runs.
/// </summary>
internal sealed class ProofLeanSetup
{
    #region Properties

    /// <summary>The toolchain's root folder: <c>bin/lean</c> is under it.</summary>
    public required string Root { get; init; }

    /// <summary>The folders of compiled modules, in the order Lean searches them.</summary>
    public IReadOnlyList<string> SearchPath { get; init; } = [];

    /// <summary>
    /// The program a pooled process runs, by its full path: the community read-eval-print loop
    /// for Lean (<c>leanprover-community/repl</c>) built against this toolchain; empty when there is
    /// none, and then items run only in fresh processes.
    /// </summary>
    public string Repl { get; init; } = "";

    /// <summary>The arguments the pooled program is started with; none for the read-eval-print loop itself.</summary>
    public IReadOnlyList<string> ReplArguments { get; init; } = [];

    /// <summary>The toolchain's folder of programs.</summary>
    public string Bin => Path.Combine(Root, "bin");

    /// <summary>The <c>lean</c> program of the toolchain.</summary>
    public string Lean => Path.Combine(Bin, OperatingSystem.IsWindows() ? "lean.exe" : "lean");

    #endregion
}
