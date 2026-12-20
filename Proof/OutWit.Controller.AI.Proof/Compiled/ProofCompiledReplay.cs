using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// The modules of a project replayed by Lean's kernel, one <c>leanchecker</c> process a module (several in one
/// process crash it), on top of the revision's library and the project's unpacked files, several modules at once as
/// the machine's admission gives room (each process takes the share of a process that maps the library).
/// <para>
/// Each module is replayed exactly once. <c>leanchecker M</c> replays every module of its search path whose name
/// begins with <c>M</c>, so a module others' names begin with (a project's root module, <c>A</c> beside
/// <c>A.B</c>) is replayed under a name of its own: its compiled files, copied as they are into a folder of the
/// process's own as the module <c>WitProofReplay_</c> and 16 hex digits, which nothing else's name begins with. Its imports are its
/// own still, found where they are. A compiled module does not hold its own name, so the copy is the module.
/// </para>
/// </summary>
internal static class ProofCompiledReplay
{
    #region Constants

    /// <summary>How the name a module is replayed under begins, when it needs one of its own.</summary>
    public const string ALIAS = "WitProofReplay_";

    /// <summary>The most of a program's standard error kept: a kernel's message names terms, and can be long.</summary>
    public const int ERROR_TAIL = 1 << 20;

    private const string ALIASES = "alias";

    private static readonly string[] PARTS = [".olean", ".olean.server", ".olean.private"];

    #endregion

    #region Functions

    /// <summary>
    /// Replays modules.
    /// </summary>
    /// <param name="request">What to replay, where, and within what.</param>
    /// <param name="admission">The admission every process takes its share from.</param>
    /// <param name="token">Ends every process.</param>
    /// <returns>Every module's replay, in the request's order.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static IReadOnlyList<ProofModuleReplay> Run(ProofCompiledReplayRequest request, ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(admission);

        var replays = new ProofModuleReplay[request.Modules.Count];
        ProofNodePlaces.Run(request.Modules.Count, request.Places, (index, ending) =>
        {
            replays[index] = One(request, index, admission, ending);
        }, token);
        return replays;
    }

    /// <summary>
    /// The name a module is replayed under: its own, or one of its own when a folder of the search path holds modules
    /// whose names begin with its name.
    /// </summary>
    /// <param name="module">The module.</param>
    /// <param name="roots">The folders of the search path.</param>
    /// <returns>The name; null when the module's own serves.</returns>
    public static string? AliasOf(string module, IEnumerable<string> roots)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(roots);

        var below = module.Replace('.', Path.DirectorySeparatorChar);
        return roots.Any(root => Directory.Exists(Path.Combine(root, below)))
            ? ALIAS + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(module)))[..16]
            : null;
    }

    #endregion

    #region Tools

    /// <summary>Replays one module in a process of its own.</summary>
    private static ProofModuleReplay One(ProofCompiledReplayRequest request, int index, ProofDegreeAdmission admission, CancellationToken token)
    {
        var module = request.Modules[index];
        var left = request.Left();
        if (left <= TimeSpan.Zero)
            return NotRun(module, ProofResultWords.TIMEOUT);

        var folder = Path.Combine(request.Folder, "module-" + index);
        Directory.CreateDirectory(folder);
        try
        {
            var revision = request.Revision.Searching(request.Files);
            var alias = AliasOf(module, [request.Files, .. request.Revision.SearchPath, Path.Combine(request.Revision.Root, "lib", "lean")]);
            var target = module;
            if (alias != null)
            {
                var aliases = Path.Combine(folder, ALIASES);
                Directory.CreateDirectory(aliases);
                foreach (var part in PARTS)
                {
                    var source = Path.Combine(request.Files, module.Replace('.', Path.DirectorySeparatorChar) + part);
                    if (File.Exists(source))
                        File.Copy(source, Path.Combine(aliases, alias + part));
                }

                revision = revision.Ahead(aliases);
                target = alias;
            }

            var roots = ProofCheckRoots.Of(request.Files, [.. request.Revision.SearchPath, request.Revision.Profile], request.Revision.Root, [folder]);
            return ProofLeanRetry.Run(() => Attempt(request, module, target, revision, folder, roots, admission, token),
                replay => replay.Execution == ProofResultWords.CRASHED && request.Left() > TimeSpan.FromSeconds(replay.Seconds ?? 0), admission, token);
        }
        finally
        {
            ProofNodeFolders.Remove(folder);
        }
    }

    /// <summary>One run of the checker on a module, under its own name or the one of its own it was given.</summary>
    private static ProofModuleReplay Attempt(ProofCompiledReplayRequest request, string module, string target, ProofLeanSetup revision, string folder, ProofCheckRoots roots,
        ProofDegreeAdmission admission, CancellationToken token)
    {
        using var share = revision.EnterImport(admission, token);
        if (!share.IsAdmitted)
            return share.Outcome == ProofDegreeShareOutcome.Cancelled ? NotRun(module, ProofResultWords.CANCELLED) : throw ProofNodeFaults.Memory();

        // A stranger's compiled files, which Lean maps and trusts: in the sandbox and the scope where the machine has them.
        var launch = ProofCompiledLaunch.Of(request.Means, revision, new ProofProcessRequest
        {
            Program = revision.Checker.Length == 0 ? revision.LeanChecker : revision.Checker,
            Arguments = revision.Checker.Length == 0 ? [target] : [.. revision.CheckerArguments, target],
            Folder = folder,
            Environment = Environment(revision, folder),
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap,
            ErrorTail = ERROR_TAIL,
            Watcher = share
        }, revision.SearchPath);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, new ProofCompiledDrain(), token));

        var (execution, outcome, refusal, message) = ProofCompiledEndings.Checker(process, roots);
        var aliased = target != module;
        return new ProofModuleReplay
        {
            Module = module,
            Execution = execution,
            Outcome = outcome,
            Refusal = refusal,
            Message = ProofCheckMessages.Normalise(aliased ? message.Replace(target, module, StringComparison.Ordinal) : message, roots),
            ExitCode = process.Ending == ProofProcessEnding.Exited ? process.ExitCode : null,
            Signal = process.Signal,
            Seconds = process.Seconds,
            PeakMemory = process.PeakMemory,
            Aliased = aliased,
            Sandbox = launch.Sandbox
        };
    }

    /// <summary>The environment of a checker: that of a Lean process, with the toolchain's root, so that it does not ask <c>lean</c> for it.</summary>
    private static IReadOnlyDictionary<string, string> Environment(ProofLeanSetup revision, string folder)
    {
        var variables = new Dictionary<string, string>(ProofLeanEnvironment.For(revision, folder, ""), StringComparer.Ordinal)
        {
            [ProofLeanEnvironment.LEAN_SYSROOT] = revision.Root
        };
        return variables;
    }

    /// <summary>A wall-clock cap for a program: what is left of the copy's, and at least a second.</summary>
    private static TimeSpan Positive(TimeSpan left)
    {
        return left > TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1);
    }

    private static ProofModuleReplay NotRun(string module, string execution, string message = "")
    {
        return new ProofModuleReplay { Module = module, Execution = execution, Outcome = ProofResultWords.UNDETERMINED, Message = message };
    }

    #endregion
}
