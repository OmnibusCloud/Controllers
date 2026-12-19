using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32.SafeHandles;
using static OutWit.Controller.AI.Proof.Processes.ProofProcessWin32;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Starts a program on Windows inside its Job Object: the process is made with its first thread
/// suspended, put into the job, and only then resumed, so that it commits nothing and starts nothing
/// outside the job. Its standard input, output and error are anonymous pipes; the process inherits
/// those three handles and nothing else of ours, and the program is found and given its arguments
/// and its whole environment as the runtime's own start of a process gives them.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProofProcessStartWindows
{
    #region Constants

    private const uint KILLED_EXIT_CODE = 1;
    private const int BUFFER_BYTES = 4096;
    private const int INHERITED = 3;

    #endregion

    #region Fields

    // Our own starts one at a time: the ends of a start's pipes are inheritable only while it lasts.
    private static readonly object START = new();

    /// <summary>
    /// For the tests: called while the program's first thread is still suspended, once it is in its job,
    /// with the handles of the process, of its first thread and of the job; on the thread that starts it.
    /// </summary>
    [ThreadStatic]
    internal static Action<nint, nint, nint>? Suspended;

    #endregion

    #region Constructors

    private ProofProcessStartWindows(nint process, int id, FileStream input, FileStream output, FileStream errors)
    {
        Process = process;
        Id = id;
        Input = input;
        Output = output;
        Errors = errors;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Starts the program in the job.
    /// </summary>
    /// <param name="request">What to start: the program, its arguments, its folder and its whole environment.</param>
    /// <param name="job">The Job Object the program runs in from its first instruction.</param>
    /// <returns>The started program: its process's handle, which the caller owns, its number and its streams.</returns>
    /// <exception cref="ProofProcessStartException">The program could not be made, put into the job or resumed.</exception>
    public static ProofProcessStartWindows Start(ProofProcessRequest request, nint job)
    {
        ArgumentNullException.ThrowIfNull(request);

        var command = new StringBuilder(ProofProcessCommandLine.Of(request.Program, request.Arguments));
        var environment = Marshal.StringToHGlobalUni(Block(request.Environment));
        var pipes = new nint[6];
        var started = default(PROCESS_INFORMATION);
        try
        {
            lock (START)
                started = Create(request, command, environment, pipes);

            if (!AssignProcessToJobObject(job, started.hProcess))
                throw Ended(started, $"The program could not be put into its job (error {Marshal.GetLastWin32Error()}).");

            Suspended?.Invoke(started.hProcess, started.hThread, job);
            if (ResumeThread(started.hThread) == RESUME_FAILED)
                throw Ended(started, $"The program could not be resumed in its job (error {Marshal.GetLastWin32Error()}).");

            CloseHandle(started.hThread);
            var input = Stream(ref pipes[1], FileAccess.Write);
            if (!request.Input)
                input.Dispose();

            return new ProofProcessStartWindows(started.hProcess, started.dwProcessId, input, Stream(ref pipes[2], FileAccess.Read), Stream(ref pipes[4], FileAccess.Read));
        }
        catch (ProofProcessStartException)
        {
            foreach (var pipe in pipes.Where(pipe => pipe != 0))
                CloseHandle(pipe);

            throw;
        }
        finally
        {
            Marshal.FreeHGlobal(environment);
        }
    }

    #endregion

    #region Tools

    /// <summary>
    /// Makes the pipes and the suspended process. The child's ends are closed here once the process has
    /// them; the parent's are left in the array: input's write end at 1, output's read end at 2, error's at 4.
    /// </summary>
    private static PROCESS_INFORMATION Create(ProofProcessRequest request, StringBuilder command, nint environment, nint[] pipes)
    {
        nint list = 0;
        var handles = Marshal.AllocHGlobal(nint.Size * INHERITED);
        try
        {
            Pipe(out pipes[0], out pipes[1], childReads: true);
            Pipe(out pipes[2], out pipes[3], childReads: false);
            Pipe(out pipes[4], out pipes[5], childReads: false);
            Marshal.WriteIntPtr(handles, 0, pipes[0]);
            Marshal.WriteIntPtr(handles, nint.Size, pipes[3]);
            Marshal.WriteIntPtr(handles, 2 * nint.Size, pipes[5]);
            list = Attributes(handles);

            var info = new STARTUPINFOEX
            {
                StartupInfo = new STARTUPINFO
                {
                    cb = Marshal.SizeOf<STARTUPINFOEX>(),
                    dwFlags = STARTF_USESTDHANDLES,
                    hStdInput = pipes[0],
                    hStdOutput = pipes[3],
                    hStdError = pipes[5]
                },
                lpAttributeList = list
            };

            const uint flags = CREATE_SUSPENDED | CREATE_UNICODE_ENVIRONMENT | EXTENDED_STARTUPINFO_PRESENT | CREATE_NO_WINDOW;
            if (!CreateProcessW(null, command, 0, 0, true, flags, environment, request.Folder, ref info, out var started))
                throw new ProofProcessStartException($"The program could not be started (error {Marshal.GetLastWin32Error()}).");

            return started;
        }
        finally
        {
            // The child's ends are its own now, or nobody's: ours are closed so that the pipes end with the tree.
            foreach (var index in new[] { 0, 3, 5 })
            {
                if (pipes[index] != 0)
                    CloseHandle(pipes[index]);

                pipes[index] = 0;
            }

            if (list != 0)
            {
                DeleteProcThreadAttributeList(list);
                Marshal.FreeHGlobal(list);
            }

            Marshal.FreeHGlobal(handles);
        }
    }

    private static void Pipe(out nint read, out nint write, bool childReads)
    {
        var attributes = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), bInheritHandle = 1 };
        if (!CreatePipe(out read, out write, ref attributes, 0))
            throw new ProofProcessStartException($"The pipes of the program could not be made (error {Marshal.GetLastWin32Error()}).");

        // Only the child's end may be inherited.
        if (!SetHandleInformation(childReads ? write : read, HANDLE_FLAG_INHERIT, 0))
            throw new ProofProcessStartException($"The pipes of the program could not be made (error {Marshal.GetLastWin32Error()}).");
    }

    /// <summary>The list of attributes that names the only handles the process inherits.</summary>
    private static nint Attributes(nint handles)
    {
        nint size = 0;
        InitializeProcThreadAttributeList(0, 1, 0, ref size);
        var list = Marshal.AllocHGlobal(size);
        if (!InitializeProcThreadAttributeList(list, 1, 0, ref size))
        {
            Marshal.FreeHGlobal(list);
            throw new ProofProcessStartException($"The start of the program could not be prepared (error {Marshal.GetLastWin32Error()}).");
        }

        if (!UpdateProcThreadAttribute(list, 0, PROC_THREAD_ATTRIBUTE_HANDLE_LIST, handles, nint.Size * INHERITED, 0, 0))
        {
            var error = Marshal.GetLastWin32Error();
            DeleteProcThreadAttributeList(list);
            Marshal.FreeHGlobal(list);
            throw new ProofProcessStartException($"The start of the program could not be prepared (error {error}).");
        }

        return list;
    }

    /// <summary>The environment block: each variable as name=value, ordered by name without regard to case, then an empty string.</summary>
    private static string Block(IReadOnlyDictionary<string, string> environment)
    {
        var block = new StringBuilder();
        foreach (var (name, value) in environment.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            block.Append(name).Append('=').Append(value).Append('\0');

        return block.Append('\0').ToString();
    }

    private static ProofProcessStartException Ended(PROCESS_INFORMATION started, string message)
    {
        TerminateProcess(started.hProcess, KILLED_EXIT_CODE);
        CloseHandle(started.hThread);
        CloseHandle(started.hProcess);
        return new ProofProcessStartException(message);
    }

    private static FileStream Stream(ref nint handle, FileAccess access)
    {
        var stream = new FileStream(new SafeFileHandle(handle, ownsHandle: true), access, BUFFER_BYTES, isAsync: false);
        handle = 0;
        return stream;
    }

    #endregion

    #region Properties

    /// <summary>The process's handle; the caller closes it.</summary>
    public nint Process { get; }

    /// <summary>The process's number.</summary>
    public int Id { get; }

    /// <summary>The program's standard input; closed already when the request asked for none.</summary>
    public FileStream Input { get; }

    /// <summary>The program's standard output.</summary>
    public FileStream Output { get; }

    /// <summary>The program's standard error.</summary>
    public FileStream Errors { get; }

    #endregion
}
