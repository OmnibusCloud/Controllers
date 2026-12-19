using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// How an ending of the toolchain's second kernel, <c>nanoda_bin</c>, maps to an execution and an
/// outcome: the table of the documents, pinned to the messages of this nanoda's version
/// (<see cref="VERIFIER"/>) as it writes them, and held by fixtures of its real endings.
/// <para>
/// Our own record of a cap or a cancel decides first, whatever the program said; a signal (a stack
/// that overflowed ends it by one on Linux and macOS) or an exception code of Windows is a crash.
/// Then the exit code: 0 is an acceptance. nanoda reports every rejection by a panic of the thread
/// that checked the declaration (exit 101), after which its main thread panics as it joins that one:
/// an exit of 101 whose checking threads' panics are each one of the pinned rejections
/// (<see cref="REJECTIONS"/>, by the place in nanoda's source and the opening of the message) is the
/// kernel's rejection; any other panic is a crash, never a rejection. An exit of 1 with nanoda's own
/// <c>Error:</c> line is its refusal of the configuration or of the export's format before it checks
/// anything: a matter of the node's setup, not of the proof. Anything else is a crash.
/// </para>
/// </summary>
internal static partial class ProofKernelEndings
{
    #region Constants

    /// <summary>The verifier's identity: the program and the version this table is pinned to (the nanoda the pinned Lean release carries).</summary>
    public const string VERIFIER = ProofKernelRun.PROGRAM + " " + ProofKernelRun.VERSION;

    /// <summary>The opening of the panic of nanoda's main thread when it joins a checking thread that panicked.</summary>
    public const string JOINED = "A thread in `check_all_declars` panicked while being joined";

    /// <summary>What Rust writes when a thread's stack overflowed.</summary>
    public const string OVERFLOWED = "has overflowed its stack";

    /// <summary>The opening of nanoda's refusal before it checks anything.</summary>
    public const string ERROR = "Error: ";

    private const int EXIT_ACCEPTED = 0;
    private const int EXIT_REFUSED = 1;
    private const int EXIT_PANICKED = 101;
    private const string MAIN = "main";
    private const string NOTE = "note: ";

    /// <summary>
    /// nanoda's rejections, as its checking threads panic with them: the place in its source (the
    /// file's name and the line) and the opening of the message. Pinned from its real endings on
    /// exports a kernel must refuse (the drills' fixtures of the tests).
    /// </summary>
    public static readonly IReadOnlyList<(string Place, string Opening)> REJECTIONS =
    [
        // A declaration's value is not of its type (a proof of another statement).
        ("tc.rs:955", "assertion failed: self.def_eq(u, v)"),

        // A declaration uses a constant the kernel does not have: one the export lacks, or an axiom outside the policy, which nanoda leaves out.
        ("tc.rs:230", "declaration not found in infer_const")
    ];

    #endregion

    #region Functions

    /// <summary>
    /// Classifies one ending of nanoda.
    /// </summary>
    /// <param name="process">How the process ended: our record of a cap or a cancel, the exit code or the signal, the end of standard error.</param>
    /// <param name="output">Its lines of standard output, in order.</param>
    /// <returns>The execution and the outcome (the words of the documents), and the message that decided them; empty when none did.</returns>
    /// <exception cref="ArgumentNullException">The process or the output is null.</exception>
    public static (string Execution, string Outcome, string Message) Classify(ProofProcessResult process, IReadOnlyList<string> output)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(output);

        var said = Lines(process.ErrorTail.Split('\n'));
        switch (process.Ending)
        {
            case ProofProcessEnding.NotStarted:
                return (ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, process.StartError);
            case ProofProcessEnding.Cancelled:
                return (ProofResultWords.CANCELLED, ProofResultWords.UNDETERMINED, "");
            case ProofProcessEnding.TimedOut:
                return (ProofResultWords.TIMEOUT, ProofResultWords.UNDETERMINED, "");
            case ProofProcessEnding.MemoryCapped:
                return (ProofResultWords.MEMORY_CAP, ProofResultWords.UNDETERMINED, "");
            case ProofProcessEnding.Signaled:
                return Crashed(said);
        }

        if (said.Any(line => line.Contains(OVERFLOWED, StringComparison.Ordinal)))
            return Crashed(said);

        switch (process.ExitCode)
        {
            case EXIT_ACCEPTED:
                return (ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED, Lines(output).LastOrDefault() ?? "");
            case EXIT_PANICKED:
                var panics = Panics(said).Where(panic => !(panic.Thread == MAIN && panic.Message.StartsWith(JOINED, StringComparison.Ordinal))).ToList();
                return panics.Count > 0 && panics.All(IsRejection)
                    ? (ProofResultWords.COMPLETED, ProofResultWords.KERNEL_REJECTED, Shown(panics[0]))
                    : Crashed(said);
            case EXIT_REFUSED when said.Count > 0 && said[0].StartsWith(ERROR, StringComparison.Ordinal):
                return (ProofResultWords.UNSUPPORTED, ProofResultWords.UNDETERMINED, said[0]);
            default:
                return Crashed(said);
        }
    }

    /// <summary>
    /// The panics a Rust program wrote, in order: the thread, the place in its source (the file's
    /// name and the line) and the message. Both forms Rust writes are read: the place on the line of
    /// the panic and the message on the lines after it, and the message in quotes before the place;
    /// the number the system gave the thread, which newer Rust writes beside its name, is left out.
    /// </summary>
    /// <param name="lines">The lines of standard error.</param>
    /// <returns>The panics.</returns>
    public static List<(string Thread, string Place, string Message)> Panics(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var panics = new List<(string, string, string)>();
        for (var index = 0; index < lines.Count; index++)
        {
            var quoted = QUOTED().Match(lines[index]);
            if (quoted.Success)
            {
                panics.Add((quoted.Groups["thread"].Value, Place(quoted.Groups["file"].Value, quoted.Groups["line"].Value), quoted.Groups["message"].Value));
                continue;
            }

            var placed = PLACED().Match(lines[index]);
            if (!placed.Success)
                continue;

            var message = new List<string>();
            while (index + 1 < lines.Count && !lines[index + 1].StartsWith(NOTE, StringComparison.Ordinal) && !PANIC().IsMatch(lines[index + 1]))
                message.Add(lines[++index]);

            panics.Add((placed.Groups["thread"].Value, Place(placed.Groups["file"].Value, placed.Groups["line"].Value), string.Join(" ", message)));
        }

        return panics;
    }

    #endregion

    #region Tools

    private static bool IsRejection((string Thread, string Place, string Message) panic)
    {
        return REJECTIONS.Any(rejection => panic.Place == rejection.Place && panic.Message.StartsWith(rejection.Opening, StringComparison.Ordinal));
    }

    /// <summary>The place in the source by the file's name alone, so that the folder the program was built in does not count.</summary>
    private static string Place(string file, string line)
    {
        var name = file.Replace('\\', '/');
        return name[(name.LastIndexOf('/') + 1)..] + ":" + line;
    }

    private static string Shown((string Thread, string Place, string Message) panic)
    {
        return panic.Place + ": " + panic.Message;
    }

    private static (string Execution, string Outcome, string Message) Crashed(IReadOnlyList<string> said)
    {
        var panics = Panics(said);
        var line = said.FirstOrDefault(text => text.Contains(OVERFLOWED, StringComparison.Ordinal))
                   ?? (panics.Count > 0 ? Shown(panics[0]) : said.LastOrDefault() ?? "");
        return (ProofResultWords.CRASHED, ProofResultWords.UNDETERMINED, line);
    }

    /// <summary>The lines that are not blank, each without the carriage return a Windows program ends it with.</summary>
    private static List<string> Lines(IEnumerable<string> lines)
    {
        return [.. lines.Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0)];
    }

    [GeneratedRegex(@"^thread '(?<thread>[^']*)'(?: \([0-9]+\))? panicked at (?<file>.+):(?<line>[0-9]+):(?<column>[0-9]+):$", RegexOptions.CultureInvariant)]
    private static partial Regex PLACED();

    [GeneratedRegex(@"^thread '(?<thread>[^']*)'(?: \([0-9]+\))? panicked at '(?<message>.*)', (?<file>.+):(?<line>[0-9]+):(?<column>[0-9]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex QUOTED();

    [GeneratedRegex(@"^thread '[^']*'(?: \([0-9]+\))? (panicked at|has overflowed)", RegexOptions.CultureInvariant)]
    private static partial Regex PANIC();

    #endregion
}
