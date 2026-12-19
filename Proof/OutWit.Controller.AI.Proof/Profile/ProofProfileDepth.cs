namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// How long a path may be on Windows where a program of a Lean toolchain opens it. Those programs do not take the
/// system's long paths, whatever its setting: <c>lean</c> opens no file past 259 characters, and <c>leantar</c>, which
/// writes the library's files from the part's folder, none past 255. The controller itself opens files of any length, so
/// only what the toolchain's programs read and write is held to the figure. <c>lean</c> writes no path as long as it
/// reads (247 characters worked, 251 did not); nothing it writes in a store or while a profile is made gets that long (238 at most).
/// On Linux and macOS there is no such limit.
/// </summary>
internal static class ProofProfileDepth
{
    #region Constants

    /// <summary>The longest path of a file, in characters, that every program of the toolchain opens on Windows, measured with the system's long paths on and off.</summary>
    public const int LONGEST = 255;

    #endregion

    #region Functions

    /// <summary>Whether the toolchain's programs open a path of a length on this platform.</summary>
    /// <param name="length">The length, in characters.</param>
    /// <returns>True when they do.</returns>
    public static bool Fits(int length)
    {
        return length <= LONGEST || !OperatingSystem.IsWindows();
    }

    /// <summary>
    /// What is wrong with a folder whose longest path the toolchain's programs do not open: figures, and no path.
    /// </summary>
    /// <param name="what">The folder in words: <c>the store's folder</c>.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="longest">The length of the longest path in it, the folder's own included.</param>
    /// <returns>The sentence, for the node's log.</returns>
    public static string TooDeep(string what, string folder, int longest)
    {
        ArgumentNullException.ThrowIfNull(folder);

        return $"{what} is too deep: its own path has {folder.Length} characters, the longest path in it would have {longest}, and Lean's programs take none past {LONGEST} on Windows";
    }

    #endregion
}
