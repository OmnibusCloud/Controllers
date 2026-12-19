using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static OutWit.Controller.AI.Proof.Degree.ProofDegreeNative;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// The page files of a Windows machine, and how far they may still grow. Windows charges every
/// Lean process of the profile the whole mapping of the profile's files in commit (they are
/// mapped copy-on-write), though the processes share the files' pages in memory; the commit limit
/// is the memory and the page files, and a page file the system manages grows by itself when the
/// charge comes near the limit. So the commit that can still be charged is the limit now and what
/// the page files may still grow by.
/// <para>
/// A page file's bounds are read from the system (<c>NtQuerySystemInformation</c>, the page files
/// with their bounds). Where it states no maximum (a file the system manages may state none), the
/// bound is Windows' documented rule for a system-managed page file: three times the memory or
/// 4 GB, whichever is larger, and at most an eighth of its volume. Either way a file is counted to
/// grow into half of the free room of its volume at most: Windows would take more, to within a
/// gibibyte of a full disk, but a check is not to fill the disk of the machine's owner.
/// </para>
/// </summary>
internal static class ProofDegreePageFiles
{
    #region Constants

    /// <summary>The share of its volume's free room a page file is counted to grow into, at most: a half.</summary>
    public const int VOLUME_SHARE = 2;

    /// <summary>The least maximum of a system-managed page file by Windows' rule: 4 GB.</summary>
    public const long SYSTEM_MANAGED_LEAST = 4L << 30;

    private const int PAGE_FILE_INFORMATION = 18;
    private const int PAGE_FILE_INFORMATION_EX = 144;
    private const uint INFO_LENGTH_MISMATCH = 0xC0000004;
    private const int BUFFER = 4096;
    private const int BUFFER_MOST = 1 << 20;
    private const string DEVICE_PREFIX = @"\??\";

    #endregion

    #region Functions

    /// <summary>
    /// How far page files may still grow, together: each up to its maximum (or the system-managed
    /// bound where none is stated), and into half of the free room of its volume at most.
    /// </summary>
    /// <param name="files">The page files.</param>
    /// <param name="memory">The machine's memory in all, in bytes.</param>
    /// <returns>The bytes; 0 when none may grow.</returns>
    public static long Growth(IReadOnlyList<ProofDegreePageFile> files, long memory)
    {
        ArgumentNullException.ThrowIfNull(files);

        long growth = 0;
        foreach (var file in files)
        {
            var most = file.Maximum >= file.Current && file.Maximum > 0 ? file.Maximum : SystemManaged(memory, file.VolumeSize);
            var room = Math.Min(most - file.Current, file.VolumeFree / VOLUME_SHARE);
            growth += Math.Max(0, room);
        }

        return growth;
    }

    /// <summary>
    /// The maximum of a system-managed page file by Windows' documented rule: three times the
    /// memory or 4 GB, whichever is larger, and at most an eighth of its volume.
    /// </summary>
    /// <param name="memory">The machine's memory in all, in bytes.</param>
    /// <param name="volume">The size of the file's volume, in bytes; 0: unknown, and then no bound of the volume.</param>
    /// <returns>The bytes.</returns>
    public static long SystemManaged(long memory, long volume)
    {
        var most = Math.Max(3 * memory, SYSTEM_MANAGED_LEAST);
        return volume > 0 ? Math.Min(most, volume / 8) : most;
    }

    /// <summary>
    /// Reads the page files of this machine; none when the system gives none or cannot be asked.
    /// Never throws.
    /// </summary>
    /// <returns>The page files.</returns>
    [SupportedOSPlatform("windows")]
    public static IReadOnlyList<ProofDegreePageFile> Read()
    {
        try
        {
            return Query(PAGE_FILE_INFORMATION_EX, withBounds: true) ?? Query(PAGE_FILE_INFORMATION, withBounds: false) ?? [];
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            return [];
        }
    }

    #endregion

    #region Tools

    /// <summary>
    /// Reads one class of the system's page file information: a chain of entries, each its size,
    /// its use and its peak in pages, its name, and for the class with bounds its least and most
    /// size in pages. Null when the class cannot be read.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static List<ProofDegreePageFile>? Query(int kind, bool withBounds)
    {
        var length = BUFFER;
        while (length <= BUFFER_MOST)
        {
            var buffer = Marshal.AllocHGlobal(length);
            try
            {
                var status = NtQuerySystemInformation(kind, buffer, (uint)length, out var needed);
                if (status == INFO_LENGTH_MISMATCH)
                {
                    length = Math.Max(length * 2, (int)Math.Min(needed, BUFFER_MOST));
                    continue;
                }

                return status == 0 ? Entries(buffer, length, needed, withBounds) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return null;
    }

    [SupportedOSPlatform("windows")]
    private static List<ProofDegreePageFile> Entries(nint buffer, int length, uint written, bool withBounds)
    {
        var files = new List<ProofDegreePageFile>();
        var page = (long)Environment.SystemPageSize;

        // The name is a counted string: two 16-bit lengths, padding to the pointer's alignment, the pointer.
        var nameSize = 4 + (nint.Size - 4) + nint.Size;
        var entrySize = 16 + nameSize + (withBounds ? 8 : 0);
        var offset = 0;
        while (written > 0 && offset + entrySize <= Math.Min(length, (int)written))
        {
            var at = buffer + offset;
            var next = Marshal.ReadInt32(at);
            var current = (uint)Marshal.ReadInt32(at, 4) * page;
            var inUse = (uint)Marshal.ReadInt32(at, 8) * page;
            var peak = (uint)Marshal.ReadInt32(at, 12) * page;
            var nameBytes = (ushort)Marshal.ReadInt16(at, 16);
            var namePointer = Marshal.ReadIntPtr(at, 16 + 4 + (nint.Size - 4));
            var name = namePointer == 0 || nameBytes == 0 ? "" : Marshal.PtrToStringUni(namePointer, nameBytes / 2);
            var minimum = withBounds ? (uint)Marshal.ReadInt32(at, 16 + nameSize) * page : 0;
            var maximum = withBounds ? (uint)Marshal.ReadInt32(at, 16 + nameSize + 4) * page : 0;
            var (free, size) = Volume(name);
            files.Add(new ProofDegreePageFile
            {
                Current = current,
                InUse = inUse,
                Peak = peak,
                Minimum = minimum,
                Maximum = maximum,
                VolumeFree = free,
                VolumeSize = size
            });

            if (next <= 0)
                break;

            offset += next;
        }

        return files;
    }

    /// <summary>The free room and the size of the volume a page file is on, from its name (<c>\??\C:\pagefile.sys</c>); zeros when it cannot be told.</summary>
    private static (long Free, long Size) Volume(string name)
    {
        var path = name.StartsWith(DEVICE_PREFIX, StringComparison.Ordinal) ? name[DEVICE_PREFIX.Length..] : name;
        if (path.Length < 2 || !char.IsAsciiLetter(path[0]) || path[1] != ':')
            return (0, 0);

        try
        {
            var drive = new DriveInfo(path[..1]);
            return drive.IsReady ? (drive.AvailableFreeSpace, drive.TotalSize) : (0, 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (0, 0);
        }
    }

    #endregion
}
