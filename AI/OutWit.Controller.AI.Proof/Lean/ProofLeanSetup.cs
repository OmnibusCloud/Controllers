namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The Lean a node runs an item with: the toolchain's root folder and the folders Lean searches
/// for compiled modules (the profile's library, and the controller's own module). The toolchain
/// finds its own core library by itself. For the pool: the read-eval-print loop built against
/// the toolchain, which a pooled process runs.
/// </summary>
internal sealed class ProofLeanSetup
{
    #region Functions

    /// <summary>The same setup with more folders on its search path, behind its own.</summary>
    /// <param name="folders">The folders.</param>
    /// <returns>The setup.</returns>
    public ProofLeanSetup Searching(params string[] folders)
    {
        return new ProofLeanSetup
        {
            Root = Root,
            SearchPath = [.. SearchPath, .. folders],
            Profile = Profile,
            Repl = Repl,
            ReplArguments = ReplArguments,
            Exporter = Exporter,
            ExporterArguments = ExporterArguments
        };
    }

    #endregion

    #region Properties

    /// <summary>The toolchain's root folder: <c>bin/lean</c> is under it.</summary>
    public required string Root { get; init; }

    /// <summary>The folders of compiled modules, in the order Lean searches them.</summary>
    public IReadOnlyList<string> SearchPath { get; init; } = [];

    /// <summary>
    /// The profile's own folder, which holds its library and its packages (their sources beside
    /// their compiled modules); empty: the search path alone names the profile. A message that
    /// names a folder under it keeps the token <c>&lt;profile&gt;</c> in its place.
    /// </summary>
    public string Profile { get; init; } = "";

    /// <summary>
    /// The program a pooled process runs, by its full path: the community read-eval-print loop
    /// for Lean (<c>leanprover-community/repl</c>) built against this toolchain; empty when there is
    /// none, and then items run only in fresh processes.
    /// </summary>
    public string Repl { get; init; } = "";

    /// <summary>The arguments the pooled program is started with; none for the read-eval-print loop itself.</summary>
    public IReadOnlyList<string> ReplArguments { get; init; } = [];

    /// <summary>
    /// The program that exports, by its full path; empty: the toolchain's own exporter
    /// (<see cref="LeanExport"/>), which is what a node runs. A program in its place is given the
    /// exporter's arguments behind its own (<see cref="ExporterArguments"/>).
    /// </summary>
    public string Exporter { get; init; } = "";

    /// <summary>The arguments the program in the exporter's place is started with, before the exporter's own.</summary>
    public IReadOnlyList<string> ExporterArguments { get; init; } = [];

    /// <summary>The toolchain's folder of programs.</summary>
    public string Bin => Path.Combine(Root, "bin");

    /// <summary>The <c>lean</c> program of the toolchain.</summary>
    public string Lean => Path.Combine(Bin, OperatingSystem.IsWindows() ? "lean.exe" : "lean");

    /// <summary>The toolchain's exporter, <c>leanexport</c>, which writes a module's declarations as NDJSON.</summary>
    public string LeanExport => Path.Combine(Bin, OperatingSystem.IsWindows() ? "leanexport.exe" : "leanexport");

    #endregion
}
