using System.IO.Enumeration;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Walks a folder without following a link: what a link leads to is never entered, whether the link
/// is a symbolic one or a junction. The walk keeps a queue of folders, so no depth of folders costs
/// stack.
/// </summary>
internal static class ProofProfileWalk
{
    #region Functions

    /// <summary>
    /// The files below a folder, links among them (a link to a folder too), in no order.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The files.</returns>
    public static IEnumerable<ProofProfileFile> Files(string folder)
    {
        var start = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).Length + 1;
        return new FileSystemEnumerable<ProofProfileFile>(folder, (ref FileSystemEntry entry) => new ProofProfileFile(Relative(ref entry, start), IsLink(ref entry) ? 0 : entry.Length, IsLink(ref entry)), Options())
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => IsLink(ref entry) || !entry.IsDirectory,
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !IsLink(ref entry)
        };
    }

    /// <summary>
    /// The folders below a folder, links not among them, in no order.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>Their full paths.</returns>
    public static IEnumerable<string> Folders(string folder)
    {
        return new FileSystemEnumerable<string>(folder, (ref FileSystemEntry entry) => entry.ToFullPath(), Options())
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => entry.IsDirectory && !IsLink(ref entry),
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !IsLink(ref entry)
        };
    }

    #endregion

    #region Tools

    private static EnumerationOptions Options()
    {
        return new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false, ReturnSpecialDirectories = false };
    }

    /// <summary>
    /// Whether an entry leads elsewhere: a symbolic link or a junction. Windows marks files it keeps
    /// in another form (deduplicated ones) as it marks links; they lead nowhere and are plain files.
    /// </summary>
    private static bool IsLink(ref FileSystemEntry entry)
    {
        return (entry.Attributes & FileAttributes.ReparsePoint) != 0 && entry.ToFileSystemInfo().LinkTarget != null;
    }

    private static string Relative(ref FileSystemEntry entry, int start)
    {
        return entry.ToFullPath()[start..].Replace(Path.DirectorySeparatorChar, '/');
    }

    #endregion
}
