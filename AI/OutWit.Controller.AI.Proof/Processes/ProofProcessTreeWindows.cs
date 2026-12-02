using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using static OutWit.Controller.AI.Proof.Processes.ProofProcessWin32;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// A program's process tree on Windows: a Job Object of its own that kills every process in it
/// when its handle closes, holds their commit together under the memory cap, runs them below
/// normal priority and ends a process on an unhandled exception without a dialog. A process the
/// program starts is in the job by itself. The program is put into the job right after it is
/// started, before it can have read its input, let alone started anything.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProofProcessTreeWindows : ProofProcessTree
{
    #region Constants

    private const uint KILLED_EXIT_CODE = 1;

    #endregion

    #region Fields

    private readonly Process m_process;
    private readonly nint m_job;
    private readonly nint m_port;
    private readonly Stream? m_input;
    private bool m_capActed;
    private bool m_exited;
    private int? m_exitCode;
    private bool m_disposed;

    #endregion

    #region Constructors

    private ProofProcessTreeWindows(Process process, nint job, nint port, Stream? input)
    {
        m_process = process;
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
        Process? process = null;
        try
        {
            var start = new ProcessStartInfo(request.Program)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                // What the caller writes goes as bytes; no mark of an encoding precedes it.
                StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                WorkingDirectory = request.Folder
            };
            foreach (var argument in request.Arguments)
                start.ArgumentList.Add(argument);

            start.Environment.Clear();
            foreach (var (name, value) in request.Environment)
                start.Environment[name] = value;

            process = Process.Start(start) ?? throw new ProofProcessStartException("The program was not started.");
            if (!AssignProcessToJobObject(job, process.Handle))
            {
                var error = Marshal.GetLastWin32Error();
                process.Kill(entireProcessTree: true);
                throw new ProofProcessStartException($"The program could not be put into its job (error {error}).");
            }

            Stream? input = null;
            if (request.Input)
                input = process.StandardInput.BaseStream;
            else
                process.StandardInput.Close();

            return new ProofProcessTreeWindows(process, job, port, input);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException or ProofProcessStartException)
        {
            process?.Dispose();
            CloseHandle(port);
            CloseHandle(job);
            throw exception as ProofProcessStartException ?? new ProofProcessStartException("The program could not be started.", exception);
        }
    }

    /// <inheritdoc />
    public override bool HasExited()
    {
        if (m_exited)
            return true;

        try
        {
            if (!m_process.HasExited)
                return false;

            m_exitCode = m_process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            m_exitCode = null;
        }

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

        try
        {
            var counters = new PROCESS_MEMORY_COUNTERS_EX { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>() };
            return K32GetProcessMemoryInfo(m_process.Handle, ref counters, counters.cb) ? (long)counters.PrivateUsage : 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            return 0;
        }
    }

    /// <inheritdoc />
    public override void Kill()
    {
        if (!TerminateJobObject(m_job, KILLED_EXIT_CODE))
        {
            try
            {
                m_process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
            {
            }
        }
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

        m_process.Dispose();
        CloseHandle(m_port);
        CloseHandle(m_job);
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
    public override Stream Output => m_process.StandardOutput.BaseStream;

    /// <inheritdoc />
    public override Stream Errors => m_process.StandardError.BaseStream;

    /// <inheritdoc />
    public override Stream? Input => m_input;

    /// <inheritdoc />
    public override int Id => m_process.Id;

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
