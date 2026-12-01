namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The Lean a node runs an item with: the toolchain's root folder and the folders Lean searches
/// for compiled modules (the profile's library, and the controller's own module). The toolchain
/// finds its own core library by itself.
/// </summary>
internal sealed class ProofLeanSetup
{
    #region Properties

    /// <summary>The toolchain's root folder: <c>bin/lean</c> is under it.</summary>
    public required string Root { get; init; }

    /// <summary>The folders of compiled modules, in the order Lean searches them.</summary>
    public IReadOnlyList<string> SearchPath { get; init; } = [];

    /// <summary>The toolchain's folder of programs.</summary>
    public string Bin => Path.Combine(Root, "bin");

    /// <summary>The <c>lean</c> program of the toolchain.</summary>
    public string Lean => Path.Combine(Bin, OperatingSystem.IsWindows() ? "lean.exe" : "lean");

    #endregion
}
