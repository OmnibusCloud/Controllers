namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Removes what the store no longer needs, and nothing else: only below the store's folder, by the
/// path as the file system follows it, and never through a link. A link met on the way, a symbolic
/// one or a junction, is removed as a link; what it leads to is not touched.
/// </summary>
internal static class ProofProfileRemoval
{
    #region Functions

    /// <summary>
    /// Removes a file, a folder with what is in it, or a link, when it is below the store's folder.
    /// What cannot be removed (a file another program holds) stays, and the next removal finds it.
    /// </summary>
    /// <param name="root">The store's folder.</param>
    /// <param name="path">What to remove.</param>
    /// <returns>True when nothing of it is left.</returns>
    public static bool Remove(string root, string path)
    {
        try
        {
            var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            var above = Path.GetDirectoryName(full);
            if (above == null)
                return false;

            // The folder it is in, as the file system follows it, and then its own name: the thing
            // itself may be a link, and is then removed as one.
            var store = ProofProfilePaths.Resolve(root);
            var real = Path.Combine(ProofProfilePaths.Resolve(above), Path.GetFileName(full));
            if (!ProofProfilePaths.IsBelow(real, store))
                return false;

            return RemoveTree(real);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            return false;
        }
    }

    #endregion

    #region Tools

    private static bool RemoveTree(string path)
    {
        var folder = new DirectoryInfo(path);
        if (folder.LinkTarget != null || !folder.Exists)
            return RemoveOne(path);

        // The links first, each as what it is, so that nothing after goes through one; then the files;
        // then the folders, the deepest first.
        var left = false;
        foreach (var file in ProofProfileWalk.Files(path).OrderByDescending(file => file.IsLink).ToList())
            left |= !RemoveOne(ProofProfilePaths.Of(path, file.Path));

        foreach (var inner in ProofProfileWalk.Folders(path).OrderByDescending(inner => inner.Length).ToList())
            left |= !RemoveFolder(inner);

        return RemoveFolder(path) && !left;
    }

    /// <summary>Removes a file, or a link to a file or a folder: the link alone.</summary>
    private static bool RemoveOne(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Attributes == (FileAttributes)(-1))
                return true;

            if (OperatingSystem.IsWindows() && (info.Attributes & FileAttributes.ReadOnly) != 0)
                info.Attributes &= ~FileAttributes.ReadOnly;

            // On Windows a link to a folder is a folder that leads elsewhere; on Linux and macOS it is a file.
            if (OperatingSystem.IsWindows() && (info.Attributes & FileAttributes.Directory) != 0)
                Directory.Delete(path, recursive: false);
            else
                File.Delete(path);

            return true;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            return false;
        }
    }

    private static bool RemoveFolder(string path)
    {
        try
        {
            Directory.Delete(path, recursive: false);
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            return false;
        }
    }

    #endregion
}
