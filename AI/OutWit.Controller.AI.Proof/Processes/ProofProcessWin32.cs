using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The calls of Windows that hold a process tree: a Job Object that kills its processes when its
/// last handle closes, holds the commit of all of them under a cap, runs them below normal
/// priority, and tells a completion port when the cap acted.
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

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern nint CreateJobObjectW(nint lpJobAttributes, string? lpName);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetInformationJobObject(nint hJob, int jobObjectInformationClass, nint lpJobObjectInformation, uint cbJobObjectInformationLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool QueryInformationJobObject(nint hJob, int jobObjectInformationClass, nint lpJobObjectInformation, uint cbJobObjectInformationLength, out uint lpReturnLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AssignProcessToJobObject(nint hJob, nint hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool TerminateJobObject(nint hJob, uint uExitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint CreateIoCompletionPort(nint fileHandle, nint existingCompletionPort, nuint completionKey, uint numberOfConcurrentThreads);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetQueuedCompletionStatus(nint completionPort, out uint lpNumberOfBytesTransferred, out nuint lpCompletionKey, out nint lpOverlapped, uint dwMilliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CloseHandle(nint hObject);

    #endregion

    #region Structures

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

    [StructLayout(LayoutKind.Sequential)]
    public struct JOBOBJECT_ASSOCIATE_COMPLETION_PORT
    {
        public nint CompletionKey;
        public nint CompletionPort;
    }

    #endregion
}
