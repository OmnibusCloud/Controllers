using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The free disk of the volume a folder is on.
/// </summary>
internal static class ProofProfileDisk
{
    #region Functions

    /// <summary>
    /// The bytes the process may still write on the volume that holds a folder.
    /// </summary>
    /// <param name="folder">The folder; it, or a folder above it, exists.</param>
    /// <returns>The bytes; -1 when the system does not say.</returns>
    public static long Free(string folder)
    {
        try
        {
            var there = Path.GetFullPath(folder);
            while (!Directory.Exists(there))
            {
                if (Path.GetDirectoryName(there) is not { Length: > 0 } above)
                    return -1;

                there = above;
            }

            // By the folder itself: a volume may be mounted below a drive's root.
            if (OperatingSystem.IsWindows())
                return GetDiskFreeSpaceExW(there + Path.DirectorySeparatorChar, out var free, out _, out _) ? (long)Math.Min(free, long.MaxValue) : -1;

            return new DriveInfo(there).AvailableFreeSpace;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) || exception is ArgumentException)
        {
            return -1;
        }
    }

    #endregion

    #region Tools

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceExW(string folder, out ulong available, out ulong total, out ulong free);

    #endregion
}
