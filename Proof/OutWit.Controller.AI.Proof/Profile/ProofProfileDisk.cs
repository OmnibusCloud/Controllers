using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The free disk of the volume a folder is on, and what a program says when there is none.
/// </summary>
internal static class ProofProfileDisk
{
    #region Constants

    /// <summary>The free bytes below which a program that failed on a volume is taken to have failed for want of disk, whatever it said.</summary>
    public const long SPENT = 64L << 20;

    /// <summary>How the programs a profile is made with say that a volume is full, or a quota spent, in every language of the system.</summary>
    private static readonly string[] FULL = ["no space left on device", "not enough space on the disk", "disk quota exceeded", "disc quota exceeded"];

    /// <summary>The numbers of the same errors of Windows, as a program that takes the system's own words writes them: the words are in the system's language.</summary>
    private static readonly string[] FULL_WINDOWS = ["(os error 112)", "(os error 39)"];

    #endregion

    #region Functions

    /// <summary>
    /// The bytes the process may still write on the volume that holds a folder.
    /// </summary>
    /// <param name="folder">The folder; it, or a folder above it, exists.</param>
    /// <returns>The bytes; -1 when the system does not say.</returns>
    public static long Free(string folder)
    {
        return Figures(folder).Free;
    }

    /// <summary>
    /// Whether two folders take their disk from the same room: volumes of one size are taken for one, as the volumes of
    /// one container are on macOS, which share what is free. Where the system does not say they are one too: the disk is
    /// then asked for once for both, and not too little.
    /// </summary>
    /// <param name="first">A folder; it, or a folder above it, exists.</param>
    /// <param name="second">The other one.</param>
    /// <returns>True when they do, or it is not known.</returns>
    public static bool IsShared(string first, string second)
    {
        var (one, other) = (Figures(first).Total, Figures(second).Total);
        return one < 0 || other < 0 || one == other;
    }

    /// <summary>
    /// Whether a program said that the volume it wrote to is full.
    /// </summary>
    /// <param name="said">What it said, before anything of it is cut.</param>
    /// <returns>True when it did.</returns>
    public static bool IsFull(string said)
    {
        ArgumentNullException.ThrowIfNull(said);

        return FULL.Any(words => said.Contains(words, StringComparison.OrdinalIgnoreCase)) || (OperatingSystem.IsWindows() && FULL_WINDOWS.Any(words => said.Contains(words, StringComparison.Ordinal)));
    }

    #endregion

    #region Tools

    /// <summary>The free bytes and the size of a folder's volume; -1 each when the system does not say.</summary>
    private static (long Free, long Total) Figures(string folder)
    {
        try
        {
            var there = Path.GetFullPath(folder);
            while (!Directory.Exists(there))
            {
                if (Path.GetDirectoryName(there) is not { Length: > 0 } above)
                    return (-1, -1);

                there = above;
            }

            // By the folder itself: a volume may be mounted below a drive's root.
            if (OperatingSystem.IsWindows())
            {
                return GetDiskFreeSpaceExW(there + Path.DirectorySeparatorChar, out var free, out var total, out _)
                    ? ((long)Math.Min(free, long.MaxValue), (long)Math.Min(total, long.MaxValue))
                    : (-1, -1);
            }

            var volume = new DriveInfo(there);
            return (volume.AvailableFreeSpace, volume.TotalSize);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) || exception is ArgumentException)
        {
            return (-1, -1);
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDiskFreeSpaceExW(string folder, out ulong available, out ulong total, out ulong free);

    #endregion
}
