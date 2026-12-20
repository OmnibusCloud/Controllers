using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using static OutWit.Controller.AI.Proof.Processes.ProofProcessPosix;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// A program's process tree on Linux and macOS: the process group the program leads from its
/// first instruction (started by <c>posix_spawn</c> into a new group), so that whatever it starts
/// is in the group unless it leaves it on purpose, and a kill of the group ends all of it. The
/// group runs at nice 10. Its memory is the resident memory of the group's processes, sampled
/// (<see cref="ProofProcessMemoryPosix"/>); on macOS the kernel's account of the program's own peak
/// is taken beside the samples. Its standard input is the null device, or a pipe the caller
/// writes when the request asks for one. A program keeps no descriptor of the caller's but its
/// three standard ones, so that the end of an input it is given is the end its caller makes: on
/// Linux every pipe is made closed at a program's start, on macOS the start closes every
/// descriptor its file actions do not name.
/// <para>
/// The group's number is the program's own; after the program has ended and been waited for, a
/// kill of the group reaches what is left of it, unless the system has given the number to a
/// new group in between, which it does not do while a member is alive.
/// </para>
/// <para>
/// Nothing of the system's ties a group to the process that started it: while the tree is not disposed it is one of
/// those that are ended with this process (<see cref="ProofProcessTreesAlive"/>).
/// </para>
/// </summary>
[UnsupportedOSPlatform("windows")]
internal sealed class ProofProcessTreePosix : ProofProcessTree
{
    #region Constants

    private const int NICE = 10;
    private const string DEV_NULL = "/dev/null";

    #endregion

    #region Fields

    private readonly int m_pid;
    private readonly FileStream m_output;
    private readonly FileStream m_errors;
    private readonly FileStream? m_input;
    private bool m_exited;
    private int? m_exitCode;
    private int? m_signal;
    private long m_ownPeak;
    private bool m_disposed;

    #endregion

    #region Constructors

    private ProofProcessTreePosix(int pid, FileStream output, FileStream errors, FileStream? input)
    {
        m_pid = pid;
        m_output = output;
        m_errors = errors;
        m_input = input;
        ProofProcessTreesAlive.Enter(pid, Kill);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Starts a program as the leader of a new process group.
    /// </summary>
    /// <param name="request">What to start.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ProofProcessStartException">A pipe could not be made, or the program could not be started.</exception>
    public static new ProofProcessTreePosix Start(ProofProcessRequest request)
    {
        var pipes = new List<int[]>();
        var actions = Marshal.AllocHGlobal(OPAQUE_SIZE);
        var attributes = Marshal.AllocHGlobal(OPAQUE_SIZE);
        var all = Marshal.AllocHGlobal(OPAQUE_SIZE);
        var none = Marshal.AllocHGlobal(OPAQUE_SIZE);
        var strings = new List<nint>();
        var started = false;
        try
        {
            var output = Pipe(pipes);
            var errors = Pipe(pipes);
            var input = request.Input ? Pipe(pipes) : null;

            Zero(actions);
            Zero(attributes);
            Zero(all);
            Zero(none);
            Check(posix_spawn_file_actions_init(actions), "posix_spawn_file_actions_init");
            Check(posix_spawnattr_init(attributes), "posix_spawnattr_init");
            try
            {
                if (input != null)
                    Check(posix_spawn_file_actions_adddup2(actions, input[0], 0), "posix_spawn_file_actions_adddup2");
                else
                    Check(posix_spawn_file_actions_addopen(actions, 0, DEV_NULL, O_RDONLY, 0), "posix_spawn_file_actions_addopen");

                Check(posix_spawn_file_actions_adddup2(actions, output[1], 1), "posix_spawn_file_actions_adddup2");
                Check(posix_spawn_file_actions_adddup2(actions, errors[1], 2), "posix_spawn_file_actions_adddup2");
                Check(posix_spawn_file_actions_addchdir_np(actions, request.Folder), "posix_spawn_file_actions_addchdir_np");
                Check(sigfillset(all), "sigfillset");
                Check(sigemptyset(none), "sigemptyset");
                var flags = (short)(POSIX_SPAWN_SETPGROUP | POSIX_SPAWN_SETSIGDEF | POSIX_SPAWN_SETSIGMASK | (OperatingSystem.IsMacOS() ? POSIX_SPAWN_CLOEXEC_DEFAULT_MAC : 0));
                Check(posix_spawnattr_setflags(attributes, flags), "posix_spawnattr_setflags");
                Check(posix_spawnattr_setpgroup(attributes, 0), "posix_spawnattr_setpgroup");
                Check(posix_spawnattr_setsigdefault(attributes, all), "posix_spawnattr_setsigdefault");
                Check(posix_spawnattr_setsigmask(attributes, none), "posix_spawnattr_setsigmask");

                var argv = Strings(strings, [request.Program, .. request.Arguments]);
                var envp = Strings(strings, request.Environment.Select(pair => pair.Key + "=" + pair.Value));
                Check(posix_spawn(out var pid, request.Program, actions, attributes, argv, envp), "posix_spawn");
                started = true;

                // The program's own ends are closed here: the caller keeps the other end of each pipe.
                close(output[1]);
                close(errors[1]);
                if (input != null)
                    close(input[0]);

                setpriority(PRIO_PGRP, pid, NICE);
                return new ProofProcessTreePosix(pid, Wrap(output[0], FileAccess.Read), Wrap(errors[0], FileAccess.Read),
                    input != null ? Wrap(input[1], FileAccess.Write) : null);
            }
            finally
            {
                posix_spawn_file_actions_destroy(actions);
                posix_spawnattr_destroy(attributes);
            }
        }
        catch (EntryPointNotFoundException exception)
        {
            throw new ProofProcessStartException("The C library lacks a call the start needs.", exception);
        }
        finally
        {
            foreach (var pointer in strings)
                Marshal.FreeCoTaskMem(pointer);

            Marshal.FreeHGlobal(actions);
            Marshal.FreeHGlobal(attributes);
            Marshal.FreeHGlobal(all);
            Marshal.FreeHGlobal(none);
            if (!started)
            {
                foreach (var pipe in pipes)
                {
                    close(pipe[0]);
                    close(pipe[1]);
                }
            }
        }
    }

    /// <inheritdoc />
    public override bool HasExited()
    {
        if (m_exited)
            return true;

        var usage = Marshal.AllocHGlobal(RUSAGE_SIZE);
        try
        {
            Zero(usage, RUSAGE_SIZE);
            var pid = wait4(m_pid, out var status, WNOHANG, usage);
            if (pid == 0)
                return false;

            if (pid == m_pid)
            {
                Record(status, Marshal.ReadInt64(usage, RUSAGE_MAXRSS_OFFSET));
            }

            // Anything else (the child is no longer ours to wait for) is taken as an end without a code.
            m_exited = true;
            return true;
        }
        finally
        {
            Marshal.FreeHGlobal(usage);
        }
    }

    /// <inheritdoc />
    public override long SampleMemory()
    {
        return ProofProcessMemoryPosix.Group(m_pid);
    }

    /// <inheritdoc />
    public override long SamplePrivate()
    {
        return HasExited() ? 0 : ProofProcessMemoryPosix.Private(m_pid);
    }

    /// <inheritdoc />
    public override void Kill()
    {
        kill(-m_pid, SIGKILL);
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        if (m_disposed)
            return;

        m_disposed = true;
        if (!HasExited())
        {
            Kill();
            for (var attempt = 0; attempt < 200 && !HasExited(); attempt++)
                Thread.Sleep(10);
        }

        ProofProcessTreesAlive.Leave(m_pid);
        m_input?.Dispose();
        m_output.Dispose();
        m_errors.Dispose();
    }

    #endregion

    #region Tools

    /// <summary>Makes a pipe whose two ends are closed in any program started after it, and keeps it in the list of those to close when the start fails.</summary>
    private static int[] Pipe(List<int[]> pipes)
    {
        var descriptors = new int[2];
        if (OperatingSystem.IsLinux())
        {
            if (pipe2(descriptors, O_CLOEXEC_LINUX) != 0)
                throw new ProofProcessStartException($"A pipe could not be made (errno {Marshal.GetLastPInvokeError()}).");
        }
        else
        {
            // macOS has no pipe2: the flag is set right after.
            if (pipe(descriptors) != 0)
                throw new ProofProcessStartException($"A pipe could not be made (errno {Marshal.GetLastPInvokeError()}).");

            fcntl(descriptors[0], F_SETFD, FD_CLOEXEC);
            fcntl(descriptors[1], F_SETFD, FD_CLOEXEC);
        }

        pipes.Add(descriptors);
        return descriptors;
    }

    private static FileStream Wrap(int descriptor, FileAccess access)
    {
        return new FileStream(new SafeFileHandle(descriptor, ownsHandle: true), access, bufferSize: 0);
    }

    private static nint[] Strings(List<nint> owned, IEnumerable<string> values)
    {
        var pointers = new List<nint>();
        foreach (var value in values)
        {
            var pointer = Marshal.StringToCoTaskMemUTF8(value);
            owned.Add(pointer);
            pointers.Add(pointer);
        }

        pointers.Add(0);
        return [.. pointers];
    }

    private static void Check(int result, string call)
    {
        if (result != 0)
            throw new ProofProcessStartException($"{call} failed (error {result}, errno {Marshal.GetLastPInvokeError()}).");
    }

    private static void Zero(nint block, int size = OPAQUE_SIZE)
    {
        for (var offset = 0; offset < size; offset += sizeof(long))
            Marshal.WriteInt64(block, offset, 0);
    }

    /// <summary>Records how the program ended, from the status of <c>wait4</c> and the peak it reports.</summary>
    private void Record(int status, long maxResident)
    {
        var signal = status & 0x7f;
        if (signal == 0)
            m_exitCode = (status >> 8) & 0xff;
        else if (signal != 0x7f)
            m_signal = signal;

        // macOS reports the program's own peak resident set, in bytes. Linux does not, for a
        // program started this way: the child runs in the parent's memory until it runs the
        // program, and the kernel counts the parent's resident set as the child's peak. There the
        // samples alone say the peak.
        m_ownPeak = OperatingSystem.IsMacOS() ? maxResident : 0;
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override Stream Output => m_output;

    /// <inheritdoc />
    public override Stream Errors => m_errors;

    /// <inheritdoc />
    public override Stream? Input => m_input;

    /// <inheritdoc />
    public override int Id => m_pid;

    /// <inheritdoc />
    public override int? ExitCode => m_exitCode;

    /// <inheritdoc />
    public override int? Signal => m_signal;

    /// <inheritdoc />
    public override bool MemoryCapActed => false;

    /// <inheritdoc />
    public override long PeakMemory => m_ownPeak;

    #endregion
}
