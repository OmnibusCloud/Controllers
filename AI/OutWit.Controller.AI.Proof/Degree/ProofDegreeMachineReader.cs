using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static OutWit.Controller.AI.Proof.Degree.ProofDegreeNative;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// Reads the figures of the machine this runs on: on Linux from <c>/proc/meminfo</c>, on Windows
/// from the system's figures of memory and commit and its page files, on macOS from the system's
/// values and its counts of pages; the cores from the runtime. A figure that cannot be read is 0; nothing throws.
/// </summary>
internal static class ProofDegreeMachineReader
{
    #region Constants

    private const string MEMINFO = "/proc/meminfo";
    private const string MEMORY_SIZE = "hw.memsize";
    private const long KIBIBYTE = 1024;

    #endregion

    #region Functions

    /// <summary>
    /// Reads the figures.
    /// </summary>
    /// <returns>The figures of this machine.</returns>
    public static ProofDegreeMachine Read()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return Windows();

            return OperatingSystem.IsMacOS() ? Mac() : Linux();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DllNotFoundException or EntryPointNotFoundException)
        {
            return new ProofDegreeMachine { Platform = Platform(), Cores = Environment.ProcessorCount, TotalMemory = 0, AvailableMemory = 0 };
        }
    }

    #endregion

    #region Tools

    private static ProofDegreePlatform Platform()
    {
        if (OperatingSystem.IsWindows())
            return ProofDegreePlatform.Windows;

        return OperatingSystem.IsMacOS() ? ProofDegreePlatform.MacOS : ProofDegreePlatform.Linux;
    }

    /// <summary>The memory in all and available now, from the kernel's lines (in KiB): what it counts as available, or, on a kernel too old to count it, the free memory with its buffers and caches.</summary>
    private static ProofDegreeMachine Linux()
    {
        long total = 0, available = -1, free = 0, buffers = 0, cached = 0;
        foreach (var line in File.ReadLines(MEMINFO))
        {
            var colon = line.IndexOf(':');
            if (colon <= 0)
                continue;

            var fields = line[(colon + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 0 || !long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var kibibytes))
                continue;

            var bytes = kibibytes * KIBIBYTE;
            switch (line[..colon])
            {
                case "MemTotal":
                    total = bytes;
                    break;
                case "MemAvailable":
                    available = bytes;
                    break;
                case "MemFree":
                    free = bytes;
                    break;
                case "Buffers":
                    buffers = bytes;
                    break;
                case "Cached":
                    cached = bytes;
                    break;
            }
        }

        return new ProofDegreeMachine
        {
            Platform = ProofDegreePlatform.Linux,
            Cores = Environment.ProcessorCount,
            TotalMemory = total,
            AvailableMemory = available >= 0 ? available : free + buffers + cached
        };
    }

    [SupportedOSPlatform("windows")]
    private static ProofDegreeMachine Windows()
    {
        var info = new PERFORMANCE_INFORMATION { cb = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>() };
        if (!K32GetPerformanceInfo(ref info, info.cb))
            return new ProofDegreeMachine { Platform = ProofDegreePlatform.Windows, Cores = Environment.ProcessorCount, TotalMemory = 0, AvailableMemory = 0 };

        var page = (long)info.PageSize;
        var total = (long)info.PhysicalTotal * page;
        return new ProofDegreeMachine
        {
            Platform = ProofDegreePlatform.Windows,
            Cores = Environment.ProcessorCount,
            TotalMemory = total,
            AvailableMemory = (long)info.PhysicalAvailable * page,
            CommitLimit = (long)info.CommitLimit * page,
            CommitCharge = (long)info.CommitTotal * page,
            PageFileGrowth = ProofDegreePageFiles.Growth(ProofDegreePageFiles.Read(), total)
        };
    }

    /// <summary>The memory in all, and the free, inactive, speculative and purgeable pages as available.</summary>
    private static ProofDegreeMachine Mac()
    {
        var size = (nint)sizeof(long);
        var total = sysctlbyname(MEMORY_SIZE, out var memory, ref size, 0, 0) == 0 ? memory : 0;

        var counts = new int[HOST_VM_INFO64_COUNT];
        var count = (uint)HOST_VM_INFO64_COUNT;
        long available = 0;
        if (host_statistics64(mach_host_self(), HOST_VM_INFO64, counts, ref count) == 0)
        {
            var pages = (long)(uint)counts[VM_FREE] + (uint)counts[VM_INACTIVE] + (uint)counts[VM_SPECULATIVE] + (uint)counts[VM_PURGEABLE];
            available = pages * Environment.SystemPageSize;
        }

        return new ProofDegreeMachine { Platform = ProofDegreePlatform.MacOS, Cores = Environment.ProcessorCount, TotalMemory = total, AvailableMemory = available };
    }

    #endregion
}
