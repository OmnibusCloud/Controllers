using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static OutWit.Controller.AI.Proof.Processes.ProofProcessPosix;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The memory of processes on Linux and macOS, as a process tree reads it: the resident memory of
/// a process group (on Linux from the lines of <c>/proc</c>, on macOS from the system's list of the
/// group), the physical footprint of a group on macOS, and what one process alone holds (on Linux its
/// anonymous resident memory, on macOS its physical footprint). Every reading that fails is 0; none throws.
/// </summary>
[UnsupportedOSPlatform("windows")]
internal static class ProofProcessMemoryPosix
{
    #region Constants

    private const int GROUP_PIDS = 4096;
    private const string PROC = "/proc";
    private const string ANONYMOUS = "RssAnon:";
    private const long KIBIBYTE = 1024;

    #endregion

    #region Functions

    /// <summary>
    /// The resident memory of a process group's processes.
    /// </summary>
    /// <param name="group">The group's number (its leader's process number).</param>
    /// <returns>The bytes; 0 when they cannot be read.</returns>
    public static long Group(int group)
    {
        try
        {
            return OperatingSystem.IsMacOS() ? GroupMac(group, RUSAGE_INFO_RESIDENT_OFFSET) : GroupLinux(group);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or EntryPointNotFoundException or DllNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>
    /// The physical footprint of a process group's processes (macOS): what they hold and have not given back, their
    /// compressed pages among it, and none of the files the system keeps mapped for them.
    /// </summary>
    /// <param name="group">The group's number (its leader's process number).</param>
    /// <returns>The bytes; 0 when they cannot be read.</returns>
    [SupportedOSPlatform("macos")]
    public static long GroupFootprint(int group)
    {
        try
        {
            return GroupMac(group, RUSAGE_INFO_FOOTPRINT_OFFSET);
        }
        catch (Exception exception) when (exception is EntryPointNotFoundException or DllNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>
    /// What one process alone holds: on Linux its anonymous resident memory (<c>RssAnon</c> of
    /// <c>/proc/&lt;pid&gt;/status</c>, a counter the kernel keeps, read without a walk of the
    /// process's mappings), on macOS its physical footprint.
    /// </summary>
    /// <param name="pid">The process.</param>
    /// <returns>The bytes; 0 when they cannot be read.</returns>
    public static long Private(int pid)
    {
        try
        {
            return OperatingSystem.IsMacOS() ? FootprintMac(pid) : AnonymousLinux(pid);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or EntryPointNotFoundException or DllNotFoundException)
        {
            return 0;
        }
    }

    #endregion

    #region Tools

    /// <summary>The resident memory of the group's processes, from their lines in <c>/proc</c>.</summary>
    private static long GroupLinux(int group)
    {
        var page = (long)Environment.SystemPageSize;
        long total = 0;
        foreach (var folder in Directory.EnumerateDirectories(PROC))
        {
            var name = Path.GetFileName(folder.AsSpan());
            if (name.IsEmpty || !char.IsAsciiDigit(name[0]))
                continue;

            string line;
            try
            {
                line = File.ReadAllText(Path.Combine(folder, "stat"));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            // pid (comm) state ppid pgrp ...: the name may hold anything, so the fields are read behind its last parenthesis.
            var end = line.LastIndexOf(')');
            if (end < 0)
                continue;

            var fields = line[(end + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 22 || !int.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var owner) || owner != group)
                continue;

            if (long.TryParse(fields[21], NumberStyles.None, CultureInfo.InvariantCulture, out var pages))
                total += pages * page;
        }

        return total;
    }

    /// <summary>One figure of the group's processes (the resident memory or the footprint), from the system's list of the group.</summary>
    private static long GroupMac(int group, int offset)
    {
        var pids = new int[GROUP_PIDS];
        var count = Math.Min(proc_listpgrppids(group, pids, pids.Length * sizeof(int)), pids.Length);
        long total = 0;
        for (var index = 0; index < count; index++)
        {
            if (pids[index] > 0)
                total += RusageMac(pids[index], offset);
        }

        return total;
    }

    /// <summary>The anonymous resident memory of a process, from its status in <c>/proc</c>.</summary>
    private static long AnonymousLinux(int pid)
    {
        foreach (var line in File.ReadLines(Path.Combine(PROC, pid.ToString(CultureInfo.InvariantCulture), "status")))
        {
            if (!line.StartsWith(ANONYMOUS, StringComparison.Ordinal))
                continue;

            // "RssAnon:\t  123456 kB": a tab behind the colon, spaces before the number.
            var fields = line[ANONYMOUS.Length..].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            return fields.Length > 0 && long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var kibibytes) ? kibibytes * KIBIBYTE : 0;
        }

        return 0;
    }

    /// <summary>The physical footprint of a process (macOS).</summary>
    private static long FootprintMac(int pid)
    {
        return RusageMac(pid, RUSAGE_INFO_FOOTPRINT_OFFSET);
    }

    /// <summary>One counter of a process's <c>rusage_info_v0</c> (macOS).</summary>
    private static long RusageMac(int pid, int offset)
    {
        var info = Marshal.AllocHGlobal(OPAQUE_SIZE);
        try
        {
            for (var position = 0; position < OPAQUE_SIZE; position += sizeof(long))
                Marshal.WriteInt64(info, position, 0);

            return proc_pid_rusage(pid, RUSAGE_INFO_V0, info) == 0 ? Marshal.ReadInt64(info, offset) : 0;
        }
        finally
        {
            Marshal.FreeHGlobal(info);
        }
    }

    #endregion
}
