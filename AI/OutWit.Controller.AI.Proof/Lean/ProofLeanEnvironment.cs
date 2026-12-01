namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The whole environment a Lean process of the controller gets: nothing of the machine's own
/// environment is passed on. A library can read what is around Lean rather than what a text says
/// (Mathlib's <c>says</c> checks its suggestion when <c>CI</c> is set), so the environment is the
/// same on every machine but for the folders: the search path, the toolchain's programs first and
/// only on the path, the home and temporary folders inside the item's folder, a panic that ends
/// the process, the nonce of the run. On Windows the system's own folder is passed too, which the
/// system's libraries need to work.
/// </summary>
internal static class ProofLeanEnvironment
{
    #region Constants

    /// <summary>The variable the controller's module reads the nonce of a run from.</summary>
    public const string NONCE = "WIT_PROOF_NONCE";

    /// <summary>The variable Lean reads its search path from.</summary>
    public const string LEAN_PATH = "LEAN_PATH";

    private const string SYSTEM_ROOT = "SystemRoot";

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
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [LEAN_PATH] = string.Join(Path.PathSeparator, setup.SearchPath),
            ["PATH"] = setup.Bin,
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

        if (nonce.Length > 0)
            variables[NONCE] = nonce;

        return variables;
    }

    #endregion
}
