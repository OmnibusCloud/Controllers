using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Confirm;

/// <summary>
/// An ending of the toolchain's comparator as a fixture holds it: the exit code, then every line it
/// printed that is not blank, standard output first and standard error after, each in its order and
/// each marked by its stream, folders of the machine already replaced by their tokens. The fixtures
/// (<c>Confirm/Fixtures</c>) are the comparator's real endings on the drills of the build server;
/// the tests of the table read them back as the process the table classifies.
/// </summary>
internal sealed class ProofConfirmFixture
{
    #region Constants

    /// <summary>
    /// The drills whose endings are fixtures. Of the table's rows: an acceptance; another statement,
    /// another definition under a primitive's name, the theorem missing; an axiom outside the policy,
    /// a native evaluation's axiom; a proof the kernel rejects; a challenge's export without an axiom
    /// the policy names, without a native axiom named to the comparator, without a primitive; no tools
    /// on the path. Of no row: a cut export; the theorem an axiom in the candidate's export, and in
    /// both; a constant only the proof uses missing, and one the statement uses.
    /// </summary>
    public static readonly IReadOnlyList<string> NAMES =
    [
        "accepted", "statement", "constant", "missing", "axiom", "native", "kernel", "policy", "native-named", "primitive", "tools",
        "truncated", "kind", "no-theorem", "dependency", "part"
    ];

    private const string EXIT = "exit ";
    private const string STDOUT = "stdout ";
    private const string STDERR = "stderr ";

    #endregion

    #region Functions

    /// <summary>The text of an ending.</summary>
    /// <param name="exitCode">The exit code; null when the program did not end by itself.</param>
    /// <param name="output">The lines of standard output.</param>
    /// <param name="errors">The text of standard error.</param>
    /// <returns>The text, with a line feed after each line.</returns>
    public static string Text(int? exitCode, IEnumerable<string> output, string errors)
    {
        var text = new StringBuilder();
        text.Append(EXIT).Append(exitCode?.ToString(CultureInfo.InvariantCulture) ?? "none").Append('\n');
        foreach (var line in Lines(output))
            text.Append(STDOUT).Append(line).Append('\n');

        foreach (var line in Lines(errors.Split('\n')))
            text.Append(STDERR).Append(line).Append('\n');

        return text.ToString();
    }

    /// <summary>Reads a fixture by its name, from the tests' folder.</summary>
    /// <param name="name">The drill's name (<see cref="NAMES"/>).</param>
    /// <returns>The fixture.</returns>
    public static ProofConfirmFixture Read(string name)
    {
        return Parse(File.ReadAllText(Path(name)));
    }

    /// <summary>The file of a fixture, in the tests' folder.</summary>
    /// <param name="name">The drill's name.</param>
    /// <returns>The path.</returns>
    public static string Path(string name)
    {
        return System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "Confirm", "Fixtures", name + ".txt");
    }

    /// <summary>Reads the text of an ending.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The fixture.</returns>
    public static ProofConfirmFixture Parse(string text)
    {
        var lines = Lines(text.Split('\n')).ToList();
        Assert.That(lines, Is.Not.Empty.And.Some.StartsWith(EXIT), "a fixture starts with its exit code");

        var exit = lines[0][EXIT.Length..];
        return new ProofConfirmFixture
        {
            Written = string.Concat(lines.Select(line => line + "\n")),
            ExitCode = int.TryParse(exit, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var code) ? code : null,
            Output = [.. lines.Where(line => line.StartsWith(STDOUT, StringComparison.Ordinal)).Select(line => line[STDOUT.Length..])],
            Errors = string.Join('\n', lines.Where(line => line.StartsWith(STDERR, StringComparison.Ordinal)).Select(line => line[STDERR.Length..]))
        };
    }

    #endregion

    #region Tools

    private static IEnumerable<string> Lines(IEnumerable<string> lines)
    {
        return lines.Select(line => line.TrimEnd('\r')).Where(line => line.Trim().Length > 0);
    }

    #endregion

    #region Properties

    /// <summary>The fixture's text, as <see cref="Text(int?, IEnumerable{string}, string)"/> writes it.</summary>
    public string Written { get; private init; } = "";

    /// <summary>The exit code; null for <c>none</c>.</summary>
    public int? ExitCode { get; private init; }

    /// <summary>The lines of standard output.</summary>
    public IReadOnlyList<string> Output { get; private init; } = [];

    /// <summary>The text of standard error.</summary>
    public string Errors { get; private init; } = "";

    /// <summary>The ending as the process runner records a program that ended by itself.</summary>
    public ProofProcessResult Process => new() { Ending = ProofProcessEnding.Exited, ExitCode = ExitCode, ErrorTail = Errors };

    #endregion
}
