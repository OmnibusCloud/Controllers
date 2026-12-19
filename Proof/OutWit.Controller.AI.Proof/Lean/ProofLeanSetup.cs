using OutWit.Controller.AI.Proof.Degree;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The Lean a node runs an item with: the toolchain's root folder and the folders Lean searches
/// for compiled modules (the profile's library, and the controller's own module). The toolchain
/// finds its own core library by itself. For the pool: the read-eval-print loop built against
/// the toolchain, which a pooled process runs. For a confirmation: the folders the toolchain's
/// comparator finds <c>which</c>, <c>git</c> and <c>env</c> in, which it asks for before it judges
/// anything (it runs none of them when it judges two exports).
/// </summary>
internal sealed class ProofLeanSetup
{
    #region Functions

    /// <summary>The same setup with more folders on its search path, behind its own.</summary>
    /// <param name="folders">The folders.</param>
    /// <returns>The setup.</returns>
    public ProofLeanSetup Searching(params string[] folders)
    {
        return Copy([.. SearchPath, .. folders]);
    }

    /// <summary>The same setup with more folders on its search path, ahead of its own.</summary>
    /// <param name="folders">The folders.</param>
    /// <returns>The setup.</returns>
    public ProofLeanSetup Ahead(params string[] folders)
    {
        return Copy([.. folders, .. SearchPath]);
    }

    /// <summary>The same setup for one package, whose imports are counted together (<see cref="ProofLeanImports"/>).</summary>
    /// <returns>The setup.</returns>
    public ProofLeanSetup ForPackage()
    {
        return Copy(SearchPath, new ProofLeanImports());
    }

    /// <summary>
    /// Takes a share of the machine for a process of the profile, which begins with its import: the one way in for every
    /// program that runs on this setup. Outside a package it is the admission's own.
    /// </summary>
    /// <param name="admission">The admission.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>The share, or why there is none.</returns>
    public ProofDegreeShare EnterImport(ProofDegreeAdmission admission, CancellationToken token)
    {
        return Imports == null ? admission.EnterImport(token) : Imports.Enter(admission, token);
    }

    #endregion

    #region Tools

    private ProofLeanSetup Copy(IReadOnlyList<string> searchPath, ProofLeanImports? imports = null)
    {
        return new ProofLeanSetup
        {
            Imports = imports ?? Imports,
            Root = Root,
            SearchPath = searchPath,
            Profile = Profile,
            Elaborator = Elaborator,
            ElaboratorArguments = ElaboratorArguments,
            Repl = Repl,
            ReplArguments = ReplArguments,
            Exporter = Exporter,
            ExporterArguments = ExporterArguments,
            Comparator = Comparator,
            ComparatorArguments = ComparatorArguments,
            Checker = Checker,
            CheckerArguments = CheckerArguments,
            Tools = Tools
        };
    }

    #endregion

    #region Properties

    /// <summary>The imports of the package the setup is for (<see cref="ForPackage"/>); null: it is for none, and an import that passed its cap stops no other.</summary>
    public ProofLeanImports? Imports { get; init; }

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
    /// The program that elaborates an item's text or a challenge's in a fresh process, by its full path; empty: the toolchain's own
    /// <c>lean</c> (<see cref="Lean"/>), which is what a node runs. A program in its place is given lean's arguments behind
    /// its own (<see cref="ElaboratorArguments"/>).
    /// </summary>
    public string Elaborator { get; init; } = "";

    /// <summary>The arguments the program in lean's place is started with, before lean's own.</summary>
    public IReadOnlyList<string> ElaboratorArguments { get; init; } = [];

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

    /// <summary>
    /// The program that judges two exports, by its full path; empty: the toolchain's own
    /// <c>lake</c> (<see cref="Lake"/>), which is what a node runs. A program in its place is given
    /// lake's arguments behind its own (<see cref="ComparatorArguments"/>).
    /// </summary>
    public string Comparator { get; init; } = "";

    /// <summary>The arguments the program in lake's place is started with, before lake's own.</summary>
    public IReadOnlyList<string> ComparatorArguments { get; init; } = [];

    /// <summary>
    /// The program that replays a module, by its full path; empty: the toolchain's own <c>leanchecker</c>
    /// (<see cref="LeanChecker"/>), which is what a node runs. A program in its place is given the checker's arguments
    /// behind its own (<see cref="CheckerArguments"/>).
    /// </summary>
    public string Checker { get; init; } = "";

    /// <summary>The arguments the program in the checker's place is started with, before the checker's own.</summary>
    public IReadOnlyList<string> CheckerArguments { get; init; } = [];

    /// <summary>
    /// The folders that hold <c>which</c>, <c>git</c> and <c>env</c>, put behind the toolchain's
    /// programs on the comparator's path: it will not judge without them. None: it cannot start.
    /// </summary>
    public IReadOnlyList<string> Tools { get; init; } = [];

    /// <summary>The toolchain's folder of programs.</summary>
    public string Bin => Path.Combine(Root, "bin");

    /// <summary>The <c>lean</c> program of the toolchain.</summary>
    public string Lean => Path.Combine(Bin, OperatingSystem.IsWindows() ? "lean.exe" : "lean");

    /// <summary>The toolchain's <c>lake</c>, whose <c>lake comparator</c> judges two exports.</summary>
    public string Lake => Path.Combine(Bin, OperatingSystem.IsWindows() ? "lake.exe" : "lake");

    /// <summary>The toolchain's checker, <c>leanchecker</c>, which replays a compiled module by Lean's kernel.</summary>
    public string LeanChecker => Path.Combine(Bin, OperatingSystem.IsWindows() ? "leanchecker.exe" : "leanchecker");

    /// <summary>The toolchain's exporter, <c>leanexport</c>, which writes a module's declarations as NDJSON.</summary>
    public string LeanExport => Path.Combine(Bin, OperatingSystem.IsWindows() ? "leanexport.exe" : "leanexport");

    #endregion
}
