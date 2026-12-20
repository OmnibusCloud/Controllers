using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// How an ending of the revision's exporter or checker, run on a project's compiled files, maps to an execution, an
/// outcome and a refusal: the table of the documents for <c>leanchecker</c> and the compiled form, pinned to the
/// messages of the toolchain's programs as they write them.
/// <para>
/// Our own record of a cap or a cancel decides first, whatever the program said; a signal, an exception code and an
/// exit the table does not name are a crash. A compiled file Lean cannot read or load (it says so in an uncaught
/// error of its own: a file that does not exist, cannot be opened, read or mapped, a header that is not a compiled
/// file's or of another version, a module it cannot find) is the refusal <c>load_error</c>, an execution that
/// completed with no mathematical outcome: never a rejection. That is said of the project's files alone: a file of the
/// library or of the toolchain that Lean cannot read is the machine's want (<see cref="ProofLeanReadFailures"/>), and the
/// copy has crashed: no answer, whatever the project is. Only <c>leanchecker</c> rejects: an error of Lean's
/// kernel while it replays a declaration of the module, or a constructor or recursor that is not the one the kernel
/// makes.
/// </para>
/// </summary>
internal static class ProofCompiledEndings
{
    #region Constants

    /// <summary>The refusal of a compiled file Lean cannot read or load.</summary>
    public const string LOAD_ERROR = "load_error";

    /// <summary>What the messages of a file Lean cannot read or load begin with, after <see cref="ProofLeanReadFailures.UNCAUGHT"/>.</summary>
    public static readonly IReadOnlyList<string> LOAD_FAILURES =
    [
        "failed to read file '", "failed to read '", "failed to open file '", "failed to stat file '", "object file '", "unknown module prefix '",
        "failed to read module data"
    ];

    /// <summary>What the messages of the kernel's rejection begin with, after <see cref="ProofLeanReadFailures.UNCAUGHT"/>: a declaration it replayed, or a constructor or recursor of an inductive.</summary>
    public static readonly IReadOnlyList<string> REJECTIONS =
        ["while replaying declaration '", "Invalid constructor ", "Invalid recursor ", "No such constructor ", "No such recursor "];

    private const int EXIT_OK = 0;
    private const int EXIT_ERROR = 1;

    #endregion

    #region Functions

    /// <summary>
    /// Classifies one ending of the exporter, run on the compiled files: it makes an export or it cannot load them.
    /// </summary>
    /// <param name="process">How its tree ended.</param>
    /// <param name="roots">The folders of the machine, the library's and the toolchain's among them.</param>
    /// <returns>The execution, the refusal (<see cref="LOAD_ERROR"/> or empty) and the message.</returns>
    /// <exception cref="ArgumentNullException">The process or the roots are null.</exception>
    public static (string Execution, string Refusal, string Message) Exporter(ProofProcessResult process, ProofCheckRoots roots)
    {
        ArgumentNullException.ThrowIfNull(process);

        if (Stopped(process) is { } stopped)
            return (stopped.Execution, "", stopped.Message);

        if (process.ExitCode == EXIT_OK)
            return (ProofResultWords.COMPLETED, "", "");

        var error = Error(process.ErrorTail);
        return process.ExitCode == EXIT_ERROR && IsLoadFailure(error) && !ProofLeanReadFailures.IsOfTheMachine(error, roots)
            ? (ProofResultWords.COMPLETED, LOAD_ERROR, error)
            : (ProofResultWords.CRASHED, "", error.Length > 0 ? error : Last(process.ErrorTail));
    }

    /// <summary>
    /// Classifies one ending of <c>leanchecker</c> on one module: it accepts it, the kernel rejects it, or it cannot
    /// load the files.
    /// </summary>
    /// <param name="process">How its tree ended.</param>
    /// <param name="roots">The folders of the machine, the library's and the toolchain's among them.</param>
    /// <returns>The execution, the outcome, the refusal (<see cref="LOAD_ERROR"/> or empty) and the message.</returns>
    /// <exception cref="ArgumentNullException">The process or the roots are null.</exception>
    public static (string Execution, string Outcome, string Refusal, string Message) Checker(ProofProcessResult process, ProofCheckRoots roots)
    {
        ArgumentNullException.ThrowIfNull(process);

        if (Stopped(process) is { } stopped)
            return (stopped.Execution, ProofResultWords.UNDETERMINED, "", stopped.Message);

        if (process.ExitCode == EXIT_OK)
            return (ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, "", "");

        var error = Error(process.ErrorTail);
        if (process.ExitCode != EXIT_ERROR || error.Length == 0)
            return (ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "", error.Length > 0 ? error : Last(process.ErrorTail));

        // The kernel's openings first: a declaration's name in a rejection may hold the words of a load failure.
        if (REJECTIONS.Any(opening => error.StartsWith(ProofLeanReadFailures.UNCAUGHT + opening, StringComparison.Ordinal)))
            return (ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, "", error);

        return IsLoadFailure(error) && !ProofLeanReadFailures.IsOfTheMachine(error, roots)
            ? (ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED, LOAD_ERROR, error)
            : (ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, "", error);
    }

    #endregion

    #region Tools

    /// <summary>An ending our own record decides: a cap, a cancel, a program that did not start, a signal.</summary>
    private static (string Execution, string Message)? Stopped(ProofProcessResult process)
    {
        return process.Ending switch
        {
            ProofProcessEnding.NotStarted => (ProofResultWords.UNSUPPORTED, process.StartError),
            ProofProcessEnding.Cancelled => (ProofResultWords.CANCELLED, ""),
            ProofProcessEnding.TimedOut => (ProofResultWords.TIMEOUT, ""),
            ProofProcessEnding.MemoryCapped => (ProofResultWords.MEMORY_CAP, ""),
            ProofProcessEnding.Signaled => (ProofResultWords.CRASHED, Last(process.ErrorTail)),
            _ => null
        };
    }

    /// <summary>The program's uncaught error: the first line Lean's runtime starts with <see cref="ProofLeanReadFailures.UNCAUGHT"/>, and the lines of its message after it, as one; empty when there is none.</summary>
    private static string Error(string tail)
    {
        var lines = tail.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var at = lines.FindIndex(line => line.StartsWith(ProofLeanReadFailures.UNCAUGHT, StringComparison.Ordinal));
        return at < 0 ? "" : string.Join(" ", lines.Skip(at).Where(line => line.Trim().Length > 0).Select(line => line.Trim()));
    }

    private static bool IsLoadFailure(string error)
    {
        return LOAD_FAILURES.Any(opening => error.StartsWith(ProofLeanReadFailures.UNCAUGHT + opening, StringComparison.Ordinal))
               || error.Contains("', invalid header", StringComparison.Ordinal) || error.Contains("', incompatible header", StringComparison.Ordinal);
    }

    private static string Last(string tail)
    {
        return tail.Split('\n').Select(line => line.TrimEnd('\r')).LastOrDefault(line => line.Trim().Length > 0) ?? "";
    }

    #endregion
}
