using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The calls of Windows that hold a process tree: a Job Object that kills its processes when its
/// last handle closes, holds the commit of all of them under a cap, runs them below normal
/// priority, and tells a completion port when the cap acted; and the call that reads what one
/// process alone has committed.
/// </summary>
internal static class ProofProcessWin32
{
    #region Constants

    /// <summary>Every process of the job is ended when the job's last handle closes.</summary>
    public const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

    /// <summary>The commit of all the job's processes together is held under a cap.</summary>
    public const uint JOB_OBJECT_LIMIT_JOB_MEMORY = 0x200;

    /// <summary>An unhandled exception ends a process at once, with no dialog of the error reporting waiting for a person.</summary>
    public const uint JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION = 0x400;

    /// <summary>Every process of the job runs in the priority class the job names.</summary>
    public const uint JOB_OBJECT_LIMIT_PRIORITY_CLASS = 0x20;

    /// <summary>The priority class below normal.</summary>
    public const uint BELOW_NORMAL_PRIORITY_CLASS = 0x4000;

    /// <summary>The class of information that sets and reads the extended limits.</summary>
    public const int JOB_OBJECT_EXTENDED_LIMIT_INFORMATION_CLASS = 9;

    /// <summary>The class of information that ties a completion port to the job.</summary>
    public const int JOB_OBJECT_ASSOCIATE_COMPLETION_PORT_CLASS = 7;

    /// <summary>The job's message: a process passed its own memory limit.</summary>
    public const uint JOB_OBJECT_MSG_PROCESS_MEMORY_LIMIT = 9;

    /// <summary>The job's message: the processes together passed the job's memory limit.</summary>
    public const uint JOB_OBJECT_MSG_JOB_MEMORY_LIMIT = 10;

    #endregion

    #region Functions

    /// <summary>Makes a Job Object.</summary>
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern nint CreateJobObjectW(nint lpJobAttributes, string? lpName);

    /// <summary>Sets a class of information of a Job Object: its limits, its completion port.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetInformationJobObject(nint hJob, int jobObjectInformationClass, nint lpJobObjectInformation, uint cbJobObjectInformationLength);

    /// <summary>Reads a class of information of a Job Object: its limits and its peaks.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryInformationJobObject(nint hJob, int jobObjectInformationClass, nint lpJobObjectInformation, uint cbJobObjectInformationLength, out uint lpReturnLength);

    /// <summary>Puts a process into a Job Object; what it starts after is in the job too.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AssignProcessToJobObject(nint hJob, nint hProcess);

    /// <summary>Ends every process of a Job Object.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool TerminateJobObject(nint hJob, uint uExitCode);

    /// <summary>Makes a completion port, which a Job Object tells its messages to.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint CreateIoCompletionPort(nint fileHandle, nint existingCompletionPort, nuint completionKey, uint numberOfConcurrentThreads);

    /// <summary>Takes one message of a completion port, waiting at most the given milliseconds.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetQueuedCompletionStatus(nint completionPort, out uint lpNumberOfBytesTransferred, out nuint lpCompletionKey, out nint lpOverlapped, uint dwMilliseconds);

    /// <summary>Closes a handle.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(nint hObject);

    /// <summary>Reads the memory counters of a process, its private commit among them.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool K32GetProcessMemoryInfo(nint hProcess, ref PROCESS_MEMORY_COUNTERS_EX ppsmemCounters, uint cb);

    #endregion

    #region Structures

    /// <summary>The basic limits of a Job Object, member for member as Windows declares them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public nuint MinimumWorkingSetSize;
        public nuint MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    /// <summary>The counters of input and output of a Job Object, member for member as Windows declares them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct IO_COUNTERS
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    /// <summary>The extended limits of a Job Object, with its peaks of commit, member for member as Windows declares them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }

    /// <summary>The completion port a Job Object tells its messages to, and the key it tells them with.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct JOBOBJECT_ASSOCIATE_COMPLETION_PORT
    {
        public nint CompletionKey;
        public nint CompletionPort;
    }

    /// <summary>The memory counters of a process, member for member as Windows declares them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_MEMORY_COUNTERS_EX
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
    }

    #endregion
}
