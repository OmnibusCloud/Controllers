namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The whole environment a Lean process of the controller gets: nothing of the machine's own
/// environment is passed on. A library can read what is around Lean rather than what a text says
/// (Mathlib's <c>says</c> checks its suggestion when <c>CI</c> is set), so the environment is the
/// same on every machine but for the folders: the search path, the toolchain's programs first and
/// only on the path, the home and temporary folders inside the process's folder, a panic that
/// ends the process, the nonce of the run. On Windows the system's own folder is passed too,
/// which the system's libraries need to work.
/// <para>
/// A pooled process (<see cref="Pool.ProofPool"/>) reads one text after another, and an
/// environment cannot change after a process starts: it is given instead the file it reads the
/// nonce of each text from, and the toolchain's root, so that it does not ask the toolchain's
/// <c>lean</c> for it again at every text.
/// </para>
/// </summary>
internal static class ProofLeanEnvironment
{
    #region Constants

    /// <summary>The variable the controller's module reads the nonce of a run from.</summary>
    public const string NONCE = "WIT_PROOF_NONCE";

    /// <summary>The variable that names the file the controller's module reads the nonce of a text from, when <see cref="NONCE"/> is not set.</summary>
    public const string NONCE_FILE = "WIT_PROOF_NONCE_FILE";

    /// <summary>The variable Lean reads its search path from.</summary>
    public const string LEAN_PATH = "LEAN_PATH";

    /// <summary>The variable Lean's own tools read the toolchain's root from, before they ask <c>lean</c> for it.</summary>
    public const string LEAN_SYSROOT = "LEAN_SYSROOT";

    private const string SYSTEM_ROOT = "SystemRoot";
    private const string PATH = "PATH";

    #endregion

    #region Functions

    /// <summary>
    /// The environment of one process.
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="folder">The process's own folder: its home and its temporary folder.</param>
    /// <param name="nonce">The nonce of the run; empty: none.</param>
    /// <returns>The variables, and nothing else.</returns>
    public static IReadOnlyDictionary<string, string> For(ProofLeanSetup setup, string folder, string nonce)
    {
        var variables = Base(setup, folder);
        if (nonce.Length > 0)
            variables[NONCE] = nonce;

        return variables;
    }

    /// <summary>
    /// The environment of a pooled process: that of one process, without a nonce, with the file
    /// it reads the nonce of each text from and the toolchain's root.
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="folder">The process's own folder: its home and its temporary folder.</param>
    /// <param name="nonceFile">The file the nonce of each text is written to before the text is given.</param>
    /// <returns>The variables, and nothing else.</returns>
    public static IReadOnlyDictionary<string, string> ForPool(ProofLeanSetup setup, string folder, string nonceFile)
    {
        var variables = Base(setup, folder);
        variables[NONCE_FILE] = nonceFile;
        variables[LEAN_SYSROOT] = setup.Root;
        return variables;
    }

    /// <summary>
    /// The environment of the toolchain's exporter: that of one process, without a nonce, with the
    /// folder of the module it exports on the search path behind the profile's, and the
    /// toolchain's root, so that it does not ask <c>lean</c> for it.
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="folder">The folder of the module, which is also the process's home and temporary folder.</param>
    /// <returns>The variables, and nothing else.</returns>
    public static IReadOnlyDictionary<string, string> ForExport(ProofLeanSetup setup, string folder)
    {
        var variables = Base(setup.Searching(folder), folder);
        variables[LEAN_SYSROOT] = setup.Root;
        return variables;
    }

    /// <summary>
    /// The environment of the toolchain's comparator: that of one process, without a nonce and
    /// without a search path (it judges two exports and imports nothing), with the toolchain's root,
    /// and with the folders of <c>which</c>, <c>git</c> and <c>env</c> behind the toolchain's programs
    /// on the path (<see cref="ProofLeanSetup.Tools"/>).
    /// </summary>
    /// <param name="setup">The toolchain and the tools' folders.</param>
    /// <param name="folder">The confirmation's own folder: its home and its temporary folder.</param>
    /// <returns>The variables, and nothing else.</returns>
    public static IReadOnlyDictionary<string, string> ForComparator(ProofLeanSetup setup, string folder)
    {
        var variables = Base(setup, folder);
        variables.Remove(LEAN_PATH);
        variables[PATH] = string.Join(Path.PathSeparator, [setup.Bin, .. setup.Tools]);
        variables[LEAN_SYSROOT] = setup.Root;
        return variables;
    }

    #endregion

    #region Tools

    private static Dictionary<string, string> Base(ProofLeanSetup setup, string folder)
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [LEAN_PATH] = string.Join(Path.PathSeparator, setup.SearchPath),
            [PATH] = setup.Bin,
            ["HOME"] = folder,
            ["LEAN_ABORT_ON_PANIC"] = "1"
        };

        if (OperatingSystem.IsWindows())
        {
            variables["USERPROFILE"] = folder;
            variables["TEMP"] = folder;
            variables["TMP"] = folder;
            if (Environment.GetEnvironmentVariable(SYSTEM_ROOT) is { Length: > 0 } system)
                variables[SYSTEM_ROOT] = system;
        }
        else
        {
            variables["TMPDIR"] = folder;
        }

        return variables;
    }

    #endregion
}
