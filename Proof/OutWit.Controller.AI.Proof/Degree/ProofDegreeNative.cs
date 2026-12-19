using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// The calls that read a machine's memory where .NET gives no figure: on Windows the commit limit
/// and charge with the physical memory (<c>GetPerformanceInfo</c>), on macOS the memory in all
/// (<c>hw.memsize</c>) and the counts of the system's pages (<c>host_statistics64</c>). Linux gives
/// them in <c>/proc/meminfo</c>.
/// </summary>
internal static class ProofDegreeNative
{
    #region Constants

    /// <summary>The kind of <c>host_statistics64</c> that counts the pages of the virtual memory (macOS).</summary>
    public const int HOST_VM_INFO64 = 4;

    /// <summary>The size of a <c>vm_statistics64</c> in 32-bit words (152 bytes).</summary>
    public const int HOST_VM_INFO64_COUNT = 38;

    /// <summary>Where the free pages stand in a <c>vm_statistics64</c>, in 32-bit words.</summary>
    public const int VM_FREE = 0;

    /// <summary>Where the inactive pages stand, in 32-bit words.</summary>
    public const int VM_INACTIVE = 2;

    /// <summary>Where the purgeable pages stand, in 32-bit words: behind four counts and nine 64-bit counters (byte 88).</summary>
    public const int VM_PURGEABLE = 22;

    /// <summary>Where the speculative pages stand, in 32-bit words (byte 92).</summary>
    public const int VM_SPECULATIVE = 23;

    private const string LIBC = "libc";

    #endregion

    #region Functions

    /// <summary>Reads the system's figures of memory and commit, in pages (Windows).</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool K32GetPerformanceInfo(ref PERFORMANCE_INFORMATION pPerformanceInformation, uint cb);

    /// <summary>Reads a class of the system's information into a buffer (Windows): the page files among them.</summary>
    [DllImport("ntdll.dll")]
    public static extern uint NtQuerySystemInformation(int informationClass, nint information, uint length, out uint returned);

    /// <summary>Reads what a process holds of memory (Windows), the private working set among it.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool K32GetProcessMemoryInfo(nint process, ref PROCESS_MEMORY_COUNTERS_EX2 counters, uint cb);

    /// <summary>Reads a value of the system by its name (macOS).</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int sysctlbyname([MarshalAs(UnmanagedType.LPUTF8Str)] string name, out long value, ref nint size, nint newValue, nint newSize);

    /// <summary>The port of the machine the process runs on (macOS).</summary>
    [DllImport(LIBC)]
    public static extern uint mach_host_self();

    /// <summary>Reads statistics of the machine (macOS).</summary>
    [DllImport(LIBC)]
    public static extern int host_statistics64(uint host, int flavor, int[] info, ref uint count);

    #endregion

    #region Structures

    /// <summary>The system's figures of memory and commit, member for member as Windows declares them; sizes in pages.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PERFORMANCE_INFORMATION
    {
        public uint cb;
        public nuint CommitTotal;
        public nuint CommitLimit;
        public nuint CommitPeak;
        public nuint PhysicalTotal;
        public nuint PhysicalAvailable;
        public nuint SystemCache;
        public nuint KernelTotal;
        public nuint KernelPaged;
        public nuint KernelNonpaged;
        public nuint PageSize;
        public uint HandleCount;
        public uint ProcessCount;
        public uint ThreadCount;
    }

    /// <summary>What a process holds of memory, member for member as Windows declares it (from Windows 10 1809): the private working set and the commit it shares among it; sizes in bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_MEMORY_COUNTERS_EX2
    {
        public uint cb;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public nuint PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    #endregion
}
