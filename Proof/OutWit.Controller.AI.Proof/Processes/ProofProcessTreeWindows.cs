using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static OutWit.Controller.AI.Proof.Processes.ProofProcessWin32;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// A program's process tree on Windows: a Job Object of its own that kills every process in it
/// when its handle closes, holds their commit together under the memory cap, runs them below
/// normal priority and ends a process on an unhandled exception without a dialog. A process the
/// program starts is in the job by itself. The program is made suspended, put into the job and only
/// then resumed (<see cref="ProofProcessStartWindows"/>): it commits nothing and starts nothing outside it.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProofProcessTreeWindows : ProofProcessTree
{
    #region Constants

    private const uint KILLED_EXIT_CODE = 1;

    #endregion

    #region Fields

    private readonly ProofProcessStartWindows m_started;
    private readonly nint m_job;
    private readonly nint m_port;
    private readonly Stream? m_input;
    private bool m_capActed;
    private bool m_exited;
    private int? m_exitCode;
    private bool m_disposed;

    #endregion

    #region Constructors

    private ProofProcessTreeWindows(ProofProcessStartWindows started, nint job, nint port, Stream? input)
    {
        m_started = started;
        m_job = job;
        m_port = port;
        m_input = input;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Starts a program in a Job Object of its own.
    /// </summary>
    /// <param name="request">What to start.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ProofProcessStartException">The job could not be made, the program could not be started, or it could not be put into the job.</exception>
    public static new ProofProcessTreeWindows Start(ProofProcessRequest request)
    {
        var job = CreateJob(request.MemoryCap, out var port);
        try
        {
            var started = ProofProcessStartWindows.Start(request, job);
            return new ProofProcessTreeWindows(started, job, port, request.Input ? started.Input : null);
        }
        catch (ProofProcessStartException)
        {
            CloseHandle(port);
            CloseHandle(job);
            throw;
        }
    }

    /// <inheritdoc />
    public override bool HasExited()
    {
        if (m_exited)
            return true;

        if (WaitForSingleObject(m_started.Process, 0) != WAIT_OBJECT_0)
            return false;

        m_exitCode = GetExitCodeProcess(m_started.Process, out var code) ? unchecked((int)code) : null;
        m_exited = true;
        return true;
    }

    /// <inheritdoc />
    public override long SampleMemory()
    {
        // The job holds the cap itself; its peak commit is what is read.
        ReadMessages();
        return PeakMemory;
    }

    /// <inheritdoc />
    public override long SamplePrivate()
    {
        if (HasExited())
            return 0;

        var counters = new PROCESS_MEMORY_COUNTERS_EX { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>() };
        return K32GetProcessMemoryInfo(m_started.Process, ref counters, counters.cb) ? (long)counters.PrivateUsage : 0;
    }

    /// <inheritdoc />
    public override void Kill()
    {
        if (!TerminateJobObject(m_job, KILLED_EXIT_CODE))
            TerminateProcess(m_started.Process, KILLED_EXIT_CODE);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        if (m_disposed)
            return;

        m_disposed = true;
        if (!HasExited())
            Kill();

        // The process does not close the standard input it handed out: the caller's end is closed here.
        try
        {
            m_input?.Dispose();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
        }

        m_started.Output.Dispose();
        m_started.Errors.Dispose();
        CloseHandle(m_started.Process);
        CloseHandle(m_port);
        CloseHandle(m_job);
    }

    /// <summary>
    /// Whether a process is in the tree's job: the program, or any process it started.
    /// </summary>
    /// <param name="processId">The process's number.</param>
    /// <returns>True when the process runs in the job; false when it does not, or is gone.</returns>
    public bool Holds(int processId)
    {
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process == 0)
            return false;

        try
        {
            return IsProcessInJob(process, m_job, out var inJob) && inJob;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    #endregion

    #region Tools

    private static nint CreateJob(long memoryCap, out nint port)
    {
        var job = CreateJobObjectW(0, null);
        if (job == 0)
            throw new ProofProcessStartException($"The job of the process tree could not be made (error {Marshal.GetLastWin32Error()}).");

        port = CreateIoCompletionPort(new nint(-1), 0, 0, 1);
        var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            BasicLimitInformation = new JOBOBJECT_BASIC_LIMIT_INFORMATION
            {
                LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION | JOB_OBJECT_LIMIT_PRIORITY_CLASS
                    | (memoryCap > 0 ? JOB_OBJECT_LIMIT_JOB_MEMORY : 0),
                PriorityClass = BELOW_NORMAL_PRIORITY_CLASS
            },
            JobMemoryLimit = memoryCap > 0 ? (nuint)memoryCap : 0
        };

        if (port == 0 || !Set(job, JOB_OBJECT_EXTENDED_LIMIT_INFORMATION_CLASS, info)
            || !Set(job, JOB_OBJECT_ASSOCIATE_COMPLETION_PORT_CLASS, new JOBOBJECT_ASSOCIATE_COMPLETION_PORT { CompletionKey = job, CompletionPort = port }))
        {
            var error = Marshal.GetLastWin32Error();
            if (port != 0)
                CloseHandle(port);

            CloseHandle(job);
            throw new ProofProcessStartException($"The limits of the process tree could not be set (error {error}).");
        }

        return job;
    }

    private static bool Set<T>(nint job, int infoClass, T info) where T : struct
    {
        var size = Marshal.SizeOf<T>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(info, buffer, fDeleteOld: false);
            return SetInformationJobObject(job, infoClass, buffer, (uint)size);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Reads the job's messages: whether the memory cap acted.</summary>
    private void ReadMessages()
    {
        while (GetQueuedCompletionStatus(m_port, out var message, out _, out _, 0))
        {
            if (message is JOB_OBJECT_MSG_JOB_MEMORY_LIMIT or JOB_OBJECT_MSG_PROCESS_MEMORY_LIMIT)
                m_capActed = true;
        }
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override Stream Output => m_started.Output;

    /// <inheritdoc />
    public override Stream Errors => m_started.Errors;

    /// <inheritdoc />
    public override Stream? Input => m_input;

    /// <inheritdoc />
    public override int Id => m_started.Id;

    /// <inheritdoc />
    public override int? ExitCode => m_exitCode;

    /// <inheritdoc />
    public override int? Signal => null;

    /// <inheritdoc />
    public override bool MemoryCapActed
    {
        get
        {
            ReadMessages();
            return m_capActed;
        }
    }

    /// <inheritdoc />
    public override long PeakMemory
    {
        get
        {
            var size = Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>();
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                return QueryInformationJobObject(m_job, JOB_OBJECT_EXTENDED_LIMIT_INFORMATION_CLASS, buffer, (uint)size, out _)
                    ? (long)Marshal.PtrToStructure<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>(buffer).PeakJobMemoryUsed
                    : 0;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }

    #endregion
}
