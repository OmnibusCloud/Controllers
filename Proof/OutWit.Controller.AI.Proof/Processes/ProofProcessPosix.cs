using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// The calls of Linux and macOS that start a program as the leader of a process group of its own
/// (<c>posix_spawn</c> with a new group, the signals at their defaults and none blocked), wait for
/// it with the kernel's account of its resources, end the whole group, and read the memory of
/// macOS processes. The C library is named <c>libc</c>, which the runtime maps to the platform's
/// own. The structures the C library keeps opaque are given room well above their size on either
/// platform and are only ever handed back to it.
/// </summary>
internal static class ProofProcessPosix
{
    #region Constants

    /// <summary>Room for an opaque structure of the C library (a <c>posix_spawnattr_t</c>, a file-actions list, a <c>sigset_t</c>).</summary>
    public const int OPAQUE_SIZE = 1024;

    /// <summary>Room for a <c>struct rusage</c> (144 bytes on 64-bit Linux and macOS).</summary>
    public const int RUSAGE_SIZE = 256;

    /// <summary>Where the peak resident set stands in a <c>struct rusage</c>: behind two <c>struct timeval</c> of 16 bytes.</summary>
    public const int RUSAGE_MAXRSS_OFFSET = 32;

    /// <summary>The flag of <c>posix_spawn</c>: the program starts in the process group the attributes name (0: a new one it leads).</summary>
    public const short POSIX_SPAWN_SETPGROUP = 0x02;

    /// <summary>The flag of <c>posix_spawn</c>: the signals of a set start at their default action.</summary>
    public const short POSIX_SPAWN_SETSIGDEF = 0x04;

    /// <summary>The flag of <c>posix_spawn</c>: the program starts with the signal mask the attributes name.</summary>
    public const short POSIX_SPAWN_SETSIGMASK = 0x08;

    /// <summary>
    /// The flag of <c>posix_spawn</c> on macOS: every descriptor the file actions do not name is
    /// closed in the program. The flag a descriptor is closed by when a program starts is set with
    /// <c>fcntl</c>, a call of a variable number of arguments, which a call from .NET does not reach
    /// right on Apple silicon (the variable arguments go on the stack there): this flag makes the
    /// program's descriptors its own whatever that flag says.
    /// </summary>
    public const short POSIX_SPAWN_CLOEXEC_DEFAULT_MAC = 0x4000;

    /// <summary><c>waitpid</c> and <c>wait4</c> return at once when the child has not ended.</summary>
    public const int WNOHANG = 1;

    /// <summary>The signal that ends a process at once.</summary>
    public const int SIGKILL = 9;

    /// <summary>Opening a file for reading.</summary>
    public const int O_RDONLY = 0;

    /// <summary>A file descriptor closed when the process runs another program (Linux).</summary>
    public const int O_CLOEXEC_LINUX = 0x80000;

    /// <summary>The command of <c>fcntl</c> that sets the flags of a descriptor.</summary>
    public const int F_SETFD = 2;

    /// <summary>The flag of a descriptor that closes it when the process runs another program.</summary>
    public const int FD_CLOEXEC = 1;

    /// <summary>Whose priority <c>setpriority</c> sets: a process group.</summary>
    public const int PRIO_PGRP = 1;

    /// <summary>The kind of <c>proc_pid_rusage</c> whose first fields are the resident size and the footprint (macOS).</summary>
    public const int RUSAGE_INFO_V0 = 0;

    /// <summary>Where the resident size stands in a <c>rusage_info_v0</c> (macOS): behind a UUID and six counters.</summary>
    public const int RUSAGE_INFO_RESIDENT_OFFSET = 64;

    /// <summary>Where the physical footprint stands in a <c>rusage_info_v0</c> (macOS): right behind the resident size.</summary>
    public const int RUSAGE_INFO_FOOTPRINT_OFFSET = 72;

    private const string LIBC = "libc";
    private const string LIBPROC = "/usr/lib/libproc.dylib";

    #endregion

    #region Functions

    /// <summary>Starts a program.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawn(out int pid, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, nint fileActions, nint attributes, nint[] argv, nint[] envp);

    /// <summary>Makes an empty list of what the started program's descriptors become.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawn_file_actions_init(nint fileActions);

    /// <summary>Releases a list of descriptor actions.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawn_file_actions_destroy(nint fileActions);

    /// <summary>Adds to the list: a descriptor of the parent becomes another descriptor of the program.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawn_file_actions_adddup2(nint fileActions, int descriptor, int newDescriptor);

    /// <summary>Adds to the list: a file is opened as a descriptor of the program.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawn_file_actions_addopen(nint fileActions, int descriptor, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, int mode);

    /// <summary>Adds to the list: the program starts in a folder (glibc 2.29 and later, macOS 10.15 and later).</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawn_file_actions_addchdir_np(nint fileActions, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    /// <summary>Makes default attributes of a start.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawnattr_init(nint attributes);

    /// <summary>Releases the attributes of a start.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawnattr_destroy(nint attributes);

    /// <summary>Sets which attributes apply.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawnattr_setflags(nint attributes, short flags);

    /// <summary>Sets the process group the program starts in.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawnattr_setpgroup(nint attributes, int group);

    /// <summary>Sets the signals that start at their default action.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawnattr_setsigdefault(nint attributes, nint signals);

    /// <summary>Sets the signal mask the program starts with.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int posix_spawnattr_setsigmask(nint attributes, nint signals);

    /// <summary>Empties a set of signals.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int sigemptyset(nint signals);

    /// <summary>Fills a set of signals.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int sigfillset(nint signals);

    /// <summary>Makes a pipe.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int pipe(int[] descriptors);

    /// <summary>Makes a pipe with flags on both ends (Linux).</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int pipe2(int[] descriptors, int flags);

    /// <summary>Sets a flag of a descriptor.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int fcntl(int descriptor, int command, int argument);

    /// <summary>Closes a descriptor.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int close(int descriptor);

    /// <summary>Waits for a child, with the kernel's account of its resources.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int wait4(int pid, out int status, int options, nint usage);

    /// <summary>Sends a signal to a process, or to a process group when the number is negative.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int kill(int pid, int signal);

    /// <summary>Sets the scheduling priority of a process or a process group.</summary>
    [DllImport(LIBC, SetLastError = true)]
    public static extern int setpriority(int which, int who, int priority);

    /// <summary>Lists the processes of a process group (macOS): the number listed.</summary>
    [DllImport(LIBPROC, SetLastError = true)]
    public static extern int proc_listpgrppids(int group, int[] buffer, int bufferSize);

    /// <summary>Reads the resources of a process (macOS).</summary>
    [DllImport(LIBPROC, SetLastError = true)]
    public static extern int proc_pid_rusage(int pid, int flavor, nint buffer);

    #endregion
}
