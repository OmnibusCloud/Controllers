namespace OutWit.Controller.AI.Proof.Live.Tests.Mock;

/// <summary>
/// The documents real runs wrote, beside the tests: a check run of nine golden items on the build
/// server, with Lean, and a replay of the small project of core Lean; and the examples the
/// controller's writers wrote. A test copies a set into a folder of its own before it changes it.
/// </summary>
internal static class ProofLiveFixtures
{
    #region Constants

    /// <summary>The folder of the check run's four documents.</summary>
    public static readonly string CHECK = Path.Combine(AppContext.BaseDirectory, "Fixtures", "check");

    /// <summary>The folder of the replay's four documents.</summary>
    public static readonly string REPLAY = Path.Combine(AppContext.BaseDirectory, "Fixtures", "replay");

    /// <summary>The folder of the controller's examples.</summary>
    public static readonly string EXAMPLES = Path.Combine(AppContext.BaseDirectory, "Examples");

    #endregion

    #region Functions

    /// <summary>
    /// Copies a set of documents into a new folder.
    /// </summary>
    /// <param name="source">The set's folder.</param>
    /// <param name="root">The folder the copy is made in.</param>
    /// <returns>The copy's folder.</returns>
    public static string Copy(string source, string root)
    {
        var folder = Path.Combine(root, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));

        return folder;
    }

    /// <summary>
    /// A folder of the test's own, removed by <see cref="Remove"/>.
    /// </summary>
    /// <returns>The folder.</returns>
    public static string Folder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "proof-live-tests", Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>Removes a folder of a test.</summary>
    /// <param name="folder">The folder.</param>
    public static void Remove(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // a temporary folder; it goes with the machine's own clean-up
        }
    }

    /// <summary>Replaces the first time a text stands in a file by another.</summary>
    /// <param name="path">The file.</param>
    /// <param name="old">The text.</param>
    /// <param name="replacement">What stands in its place.</param>
    public static void Replace(string path, string old, string replacement)
    {
        var text = File.ReadAllText(path);
        var at = text.IndexOf(old, StringComparison.Ordinal);
        Assert.That(at, Is.GreaterThanOrEqualTo(0), $"{Path.GetFileName(path)} holds {old}");
        File.WriteAllText(path, text[..at] + replacement + text[(at + old.Length)..]);
    }

    #endregion
}
