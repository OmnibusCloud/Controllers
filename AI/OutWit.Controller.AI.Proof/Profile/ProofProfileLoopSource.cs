namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The sources of the read-eval-print loop a pooled process runs, the program of the Lean community
/// (<c>leanprover-community/repl</c>, Apache-2.0): every file the program is built from, as the
/// repository has it at the pinned commit, and its licence. The assembly carries them, so a node
/// builds the loop without the network and without git. The program's own tests, its readme and the
/// settings of editors and build servers are not among them.
/// </summary>
internal static class ProofProfileLoopSource
{
    #region Constants

    /// <summary>Where the sources are from.</summary>
    public const string REPOSITORY = "https://github.com/leanprover-community/repl";

    /// <summary>The tag made for the profile's Lean.</summary>
    public const string TAG = "v4.36.0";

    /// <summary>The tag's commit.</summary>
    public const string COMMIT = "1b9fdf8ab81e52ba8651207c07e405129de2ffbe";

    /// <summary>The name <c>lake</c> knows the program by.</summary>
    public const string PROGRAM = "repl";

    /// <summary>How the names of the sources in the assembly begin.</summary>
    public const string RESOURCES = "OutWit.Controller.AI.Proof.Profile.Repl/";

    #endregion

    #region Fields

    private static readonly ProofProfileSource SOURCE = new(RESOURCES);

    #endregion

    #region Functions

    /// <summary>The names of the files, with forward slashes, in their order.</summary>
    /// <returns>The names.</returns>
    public static IReadOnlyList<string> Names()
    {
        return SOURCE.Names();
    }

    /// <summary>A file's bytes.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="InvalidOperationException">The assembly carries no such file.</exception>
    public static byte[] Read(string name)
    {
        return SOURCE.Read(name);
    }

    /// <summary>Writes the sources into a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <exception cref="IOException">A file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
    public static void Write(string folder)
    {
        SOURCE.Write(folder);
    }

    #endregion

    #region Properties

    /// <summary>The sources.</summary>
    public static ProofProfileSource Source => SOURCE;

    /// <summary>The list of the files; its SHA-256 stands for the sources.</summary>
    public static ProofProfileList List => SOURCE.List;

    #endregion
}
