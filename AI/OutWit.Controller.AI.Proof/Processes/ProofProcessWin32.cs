using System.Runtime.InteropServices;
using System.Text;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The calls of Windows that hold a process tree: a Job Object that kills its processes when its
/// last handle closes, holds the commit of all of them under a cap, runs them below normal
/// priority, and tells a completion port when the cap acted; the start of a program suspended,
/// with pipes for its standard streams and nothing else of ours inherited, so that it is in its job
/// before it runs; and the calls that read what one process alone has committed and how it ended.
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

    /// <summary>The process is made with its first thread suspended: it runs no instruction until the thread is resumed.</summary>
    public const uint CREATE_SUSPENDED = 0x4;

    /// <summary>The environment block is of UTF-16 strings.</summary>
    public const uint CREATE_UNICODE_ENVIRONMENT = 0x400;

    /// <summary>The start information carries a list of attributes.</summary>
    public const uint EXTENDED_STARTUPINFO_PRESENT = 0x80000;

    /// <summary>The process gets no console window.</summary>
    public const uint CREATE_NO_WINDOW = 0x08000000;

    /// <summary>The start information names the standard streams.</summary>
    public const int STARTF_USESTDHANDLES = 0x100;

    /// <summary>A handle's flag: a process made with inheritance gets it.</summary>
    public const uint HANDLE_FLAG_INHERIT = 0x1;

    /// <summary>The attribute that names the only handles a new process inherits.</summary>
    public const nint PROC_THREAD_ATTRIBUTE_HANDLE_LIST = 0x20002;

    /// <summary>What a wait returns when the object was signalled: a process that ended.</summary>
    public const uint WAIT_OBJECT_0 = 0;

    /// <summary>What resuming a thread returns when it failed.</summary>
    public const uint RESUME_FAILED = 0xFFFFFFFF;

    /// <summary>The right to read what a process is: its job among it.</summary>
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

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

    /// <summary>Makes an anonymous pipe: a handle to read and a handle to write.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CreatePipe(out nint hReadPipe, out nint hWritePipe, ref SECURITY_ATTRIBUTES lpPipeAttributes, uint nSize);

    /// <summary>Sets a flag of a handle: whether a new process may inherit it.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetHandleInformation(nint hObject, uint dwMask, uint dwFlags);

    /// <summary>Makes a list of attributes for a new process, or says its size.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool InitializeProcThreadAttributeList(nint lpAttributeList, int dwAttributeCount, int dwFlags, ref nint lpSize);

    /// <summary>Sets an attribute of the list.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UpdateProcThreadAttribute(nint lpAttributeList, uint dwFlags, nint attribute, nint lpValue, nint cbSize, nint lpPreviousValue, nint lpReturnSize);

    /// <summary>Releases a list of attributes.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern void DeleteProcThreadAttributeList(nint lpAttributeList);

    /// <summary>Makes a process.</summary>
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool CreateProcessW(string? lpApplicationName, StringBuilder lpCommandLine, nint lpProcessAttributes, nint lpThreadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandles, uint dwCreationFlags, nint lpEnvironment, string? lpCurrentDirectory,
        ref STARTUPINFOEX lpStartupInfo, out PROCESS_INFORMATION lpProcessInformation);

    /// <summary>Resumes a suspended thread.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint ResumeThread(nint hThread);

    /// <summary>Waits for an object at most the given milliseconds.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern uint WaitForSingleObject(nint hHandle, uint dwMilliseconds);

    /// <summary>Reads a process's exit code.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetExitCodeProcess(nint hProcess, out uint lpExitCode);

    /// <summary>Ends a process.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool TerminateProcess(nint hProcess, uint uExitCode);

    /// <summary>Opens a process by its number.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    /// <summary>Says whether a process is in a Job Object.</summary>
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsProcessInJob(nint processHandle, nint jobHandle, [MarshalAs(UnmanagedType.Bool)] out bool result);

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

    /// <summary>Whether a handle made with these attributes may be inherited, member for member as Windows declares them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SECURITY_ATTRIBUTES
    {
        public int nLength;
        public nint lpSecurityDescriptor;
        public int bInheritHandle;
    }

    /// <summary>How a process starts, member for member as Windows declares it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct STARTUPINFO
    {
        public int cb;
        public nint lpReserved;
        public nint lpDesktop;
        public nint lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public nint lpReserved2;
        public nint hStdInput;
        public nint hStdOutput;
        public nint hStdError;
    }

    /// <summary>How a process starts, with a list of attributes, member for member as Windows declares it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct STARTUPINFOEX
    {
        public STARTUPINFO StartupInfo;
        public nint lpAttributeList;
    }

    /// <summary>A new process and its first thread, member for member as Windows declares them.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct PROCESS_INFORMATION
    {
        public nint hProcess;
        public nint hThread;
        public int dwProcessId;
        public int dwThreadId;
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
