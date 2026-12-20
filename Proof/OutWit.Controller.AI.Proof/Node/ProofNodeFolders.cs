namespace OutWit.Controller.AI.Proof.Node;

/// <summary>Removes the folders of a package's entries as they are done, so that a package never holds more of the disk than the entries at work.</summary>
internal static class ProofNodeFolders
{
    #region Functions

    /// <summary>Removes a folder with what is in it; what cannot be removed goes with the package's own folder.</summary>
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
            // A program that was just ended may still hold a file (Windows).
        }
    }

    /// <summary>
    /// Makes the files of a folder ones that can be removed: Windows removes no file that is marked read-only, as git marks
    /// those of its packs. A link is left as it is, and nothing behind it is touched; what cannot be marked stays.
    /// </summary>
    /// <param name="folder">The folder.</param>
    public static void Writable(string folder)
    {
        if (!OperatingSystem.IsWindows() || !Directory.Exists(folder))
            return;

        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        try
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options).Where(file => file.IsReadOnly))
            {
                try
                {
                    file.IsReadOnly = false;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // It stays, and the folder with it.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A folder went while it was read.
        }
    }

    /// <summary>Removes a file, when it can.</summary>
    /// <param name="file">The file.</param>
    public static void RemoveFile(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It goes with the package's own folder.
        }
    }

    #endregion
}
