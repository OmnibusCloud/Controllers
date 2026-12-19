using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// A real ending of a program of the full stage as a fixture holds it: the exit code or the signal,
/// then every line it printed that is not blank, standard output first and standard error after, each
/// marked by its stream, folders of the machine already replaced by their tokens, and what differs from
/// one run to the next on one machine taken out (<see cref="Canonical"/>). The fixtures
/// (<c>Replay/Fixtures</c>) are the programs' endings on the drills of the build server; an ending that
/// differs by platform has a fixture of each (<c>&lt;name&gt;.&lt;platform&gt;.txt</c>), one that does
/// not has one (<c>&lt;name&gt;.txt</c>). The tests of the tables read them back as the process they classify.
/// </summary>
internal sealed partial class ProofReplayFixture
{
    #region Constants

    /// <summary>
    /// The drills whose endings are fixtures, with the execution and the outcome the tables give each:
    /// nanoda's acceptance, its rejections of a proof of another statement and of an axiom outside the
    /// policy, its stack that overflowed on a deep unfolding, a panic that is no rejection, its refusal of
    /// an export it cannot open; the comparator's rejection by Lean's kernel, and its ending on the deep unfolding.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, string Execution, string Outcome)> DRILLS =
    [
        ("kernel-accepted", "completed", "accepted"),
        ("kernel-type", "completed", "kernel_rejected"),
        ("kernel-axiom", "completed", "kernel_rejected"),
        ("kernel-overflow", "crashed", "undetermined"),
        ("kernel-panic", "crashed", "undetermined"),
        ("kernel-start", "unsupported", "undetermined"),
        ("compare-kernel", "completed", "kernel_rejected"),
        ("compare-deep", "completed", "kernel_rejected")
    ];

    private const string EXIT = "exit ";
    private const string SIGNAL = "signal ";
    private const string STDOUT = "stdout ";
    private const string STDERR = "stderr ";
    private const string NONE = "none";
    private const string NOTE = "note: ";
    private const string CHECKING_THREAD = "thread 'thread_N'";

    #endregion

    #region Functions

    /// <summary>The text of an ending.</summary>
    /// <param name="exitCode">The exit code; null when the program did not exit.</param>
    /// <param name="signal">The signal it died by; null when none.</param>
    /// <param name="output">The lines of standard output.</param>
    /// <param name="errors">The text of standard error.</param>
    /// <returns>The text, with a line feed after each line.</returns>
    public static string Text(int? exitCode, int? signal, IEnumerable<string> output, string errors)
    {
        var text = new StringBuilder();
        text.Append(signal != null ? SIGNAL + signal.Value.ToString(CultureInfo.InvariantCulture) : EXIT + (exitCode?.ToString(CultureInfo.InvariantCulture) ?? NONE)).Append('\n');
        foreach (var line in Lines(output))
            text.Append(STDOUT).Append(line).Append('\n');

        foreach (var line in Lines(errors.Split('\n')))
            text.Append(STDERR).Append(line).Append('\n');

        return text.ToString();
    }

    /// <summary>
    /// An ending's text without what differs from one run to the next: the number the system gave a
    /// thread is left out, a checking thread's own number is a token, and a thread's panic that repeats
    /// one written before it (several threads that each met the same rejection, in any order) is written once.
    /// </summary>
    /// <param name="text">The text of an ending.</param>
    /// <returns>The text as a fixture holds it.</returns>
    public static string Canonical(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var lines = Lines(text.Split('\n')).Select(Tokens).ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new StringBuilder();
        var index = 0;
        while (index < lines.Count)
        {
            if (!PANIC().IsMatch(lines[index]))
            {
                kept.Append(lines[index++]).Append('\n');
                continue;
            }

            var block = new StringBuilder().Append(lines[index++]).Append('\n');
            while (index < lines.Count && !PANIC().IsMatch(lines[index]) && !lines[index].StartsWith(STDERR + NOTE, StringComparison.Ordinal))
                block.Append(lines[index++]).Append('\n');

            if (seen.Add(block.ToString()))
                kept.Append(block);
        }

        return kept.ToString();
    }

    /// <summary>The file of a drill's fixture for a platform: its own when there is one, else the one of every platform.</summary>
    /// <param name="name">The drill.</param>
    /// <param name="platform">The platform (<c>linux-x64</c>, <c>win-x64</c>, <c>osx-arm64</c>).</param>
    /// <returns>The path; the file may be missing.</returns>
    public static string Path(string name, string platform)
    {
        var own = System.IO.Path.Combine(Folder, $"{name}.{platform}.txt");
        return File.Exists(own) ? own : System.IO.Path.Combine(Folder, name + ".txt");
    }

    /// <summary>Every fixture of a drill: its own of each platform, or the one of every platform.</summary>
    /// <param name="name">The drill.</param>
    /// <returns>The paths.</returns>
    public static IReadOnlyList<string> All(string name)
    {
        return [.. Directory.GetFiles(Folder, name + ".*txt").Where(path => System.IO.Path.GetFileName(path) == name + ".txt" || System.IO.Path.GetFileName(path).Split('.').Length == 3)];
    }

    /// <summary>Reads a fixture.</summary>
    /// <param name="path">Its file.</param>
    /// <returns>The fixture.</returns>
    public static ProofReplayFixture Read(string path)
    {
        var lines = Lines(File.ReadAllText(path).Split('\n')).ToList();
        Assert.That(lines, Is.Not.Empty, "a fixture starts with its exit code or its signal");
        var head = lines[0];
        int? exitCode = head.StartsWith(EXIT, StringComparison.Ordinal) && head[EXIT.Length..] != NONE ? int.Parse(head[EXIT.Length..], CultureInfo.InvariantCulture) : null;
        int? signal = head.StartsWith(SIGNAL, StringComparison.Ordinal) ? int.Parse(head[SIGNAL.Length..], CultureInfo.InvariantCulture) : null;
        return new ProofReplayFixture
        {
            Written = string.Join("", lines.Select(line => line + "\n")),
            ExitCode = exitCode,
            Signal = signal,
            Output = [.. lines.Where(line => line.StartsWith(STDOUT, StringComparison.Ordinal)).Select(line => line[STDOUT.Length..])],
            Errors = string.Join('\n', lines.Where(line => line.StartsWith(STDERR, StringComparison.Ordinal)).Select(line => line[STDERR.Length..]))
        };
    }

    /// <summary>The ending as the runner gives it to a table.</summary>
    /// <returns>The process's result.</returns>
    public ProofProcessResult Process()
    {
        return new ProofProcessResult
        {
            Ending = Signal != null ? ProofProcessEnding.Signaled : ProofProcessEnding.Exited,
            ExitCode = ExitCode,
            Signal = Signal,
            ErrorTail = Errors
        };
    }

    private static IEnumerable<string> Lines(IEnumerable<string> lines)
    {
        return lines.Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0);
    }

    private static string Tokens(string line)
    {
        return CHECKING().Replace(NUMBERED().Replace(line, "thread '${name}'"), CHECKING_THREAD);
    }

    [GeneratedRegex(@"thread '(?<name>[^']*)' \([0-9]+\)", RegexOptions.CultureInvariant)]
    private static partial Regex NUMBERED();

    [GeneratedRegex(@"thread 'thread_[0-9]+'", RegexOptions.CultureInvariant)]
    private static partial Regex CHECKING();

    [GeneratedRegex(@"^stderr thread '[^']*' (panicked at|has overflowed)", RegexOptions.CultureInvariant)]
    private static partial Regex PANIC();

    #endregion

    #region Properties

    /// <summary>The fixtures' folder, in the tests' folder.</summary>
    public static string Folder => System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "Replay", "Fixtures");

    /// <summary>The fixture's text as written.</summary>
    public required string Written { get; init; }

    /// <summary>The exit code; null when the program did not exit.</summary>
    public int? ExitCode { get; init; }

    /// <summary>The signal; null when none.</summary>
    public int? Signal { get; init; }

    /// <summary>The lines of standard output.</summary>
    public IReadOnlyList<string> Output { get; init; } = [];

    /// <summary>Standard error.</summary>
    public string Errors { get; init; } = "";

    #endregion
}
