using System.Text.Json;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Fixed things a Lean process says about one assembled item, written as <c>lean --json</c>
/// writes them, for the tests that read them without Lean: the item (a challenge and a proof
/// body, assembled under the profile's header), its messages, its report.
/// <para>
/// The item's text, line by line: 1 <c>import Mathlib</c>, 2 <c>import WitProof</c>, 3 the
/// item's budget, 4 <c>open Nat</c>, 5 the challenge's namespace, 6 its measuring command under
/// the profile's budget, 7 the challenge, 8 the end of its namespace, 9 the solution's measuring
/// command, 10 the challenge's head, 11 and 12 the proof body, 13 the report command. The lines
/// are the same whatever the item's budget.
/// </para>
/// </summary>
internal static class ProofLeanFixtures
{
    #region Constants

    /// <summary>The challenge of the item.</summary>
    public const string CHALLENGE = "theorem add_zero_eq (n : Nat) : n + 0 = n := by sorry";

    /// <summary>The solution of the item: a proof body of two lines.</summary>
    public const string SOLUTION = "by\n  simp";

    /// <summary>The nonce of the fixed run.</summary>
    public const string NONCE = "0123456789abcdef0123456789abcdef";

    /// <summary>The line of the challenge.</summary>
    public const int CHALLENGE_LINE = 7;

    /// <summary>The line of the item's opened namespace.</summary>
    public const int OPEN_LINE = 4;

    /// <summary>The first line of the proof body.</summary>
    public const int SOLUTION_LINE = 11;

    /// <summary>The line of the report command.</summary>
    public const int REPORT_LINE = 13;

    /// <summary>The file name Lean is given.</summary>
    public const string FILE = ProofLeanItem.FILE_NAME;

    #endregion

    #region Functions

    /// <summary>The item, assembled as a node assembles it.</summary>
    /// <param name="budget">The item's budget, in thousands of heartbeats.</param>
    /// <param name="allowNative">Whether the run permits the axioms of a native evaluation.</param>
    /// <returns>The item, in a folder that is never written.</returns>
    public static ProofLeanItem Item(long budget = 200_000, bool allowNative = false)
    {
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var solution = ProofLangSanitizer.Solution(challenge, SOLUTION).Value!;
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = budget };
        var assembly = ProofLangAssembler.Assemble(header, solution, [ProofLangSanitizer.Open("Nat").Value!]);
        return new ProofLeanItem { Folder = Path.Combine(Path.GetTempPath(), "proof-lean-fixture"), Assembly = assembly, ImportLines = 2, AllowNative = allowNative };
    }

    /// <summary>A message line as <c>lean --json</c> writes it.</summary>
    /// <param name="severity">The severity's word.</param>
    /// <param name="line">The line it starts on.</param>
    /// <param name="column">The column it starts at.</param>
    /// <param name="data">What it says.</param>
    /// <returns>The line.</returns>
    public static string Message(string severity, int line, int column, string data)
    {
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["severity"] = severity,
            ["pos"] = new Dictionary<string, int> { ["line"] = line, ["column"] = column },
            ["keepFullRange"] = false,
            ["isSilent"] = false,
            ["fileName"] = FILE,
            ["endPos"] = new Dictionary<string, int> { ["line"] = line, ["column"] = column + 4 },
            ["data"] = data,
            ["caption"] = "",
            ["kind"] = "[anonymous]"
        });
    }

    /// <summary>An error line.</summary>
    /// <param name="line">The line it starts on.</param>
    /// <param name="data">What it says.</param>
    /// <returns>The line.</returns>
    public static string Error(int line, string data)
    {
        return Message("error", line, 2, data);
    }

    /// <summary>The warning Lean gives about the challenge's <c>sorry</c>.</summary>
    /// <returns>The line.</returns>
    public static string SorryWarning()
    {
        return Message("warning", CHALLENGE_LINE, 8, "declaration uses 'sorry'");
    }

    /// <summary>The report's text as the controller's module writes it.</summary>
    /// <param name="change">Changes the members before they are written.</param>
    /// <returns>The text.</returns>
    public static string ReportText(Action<Dictionary<string, object?>>? change = null)
    {
        var members = ReportMembers();
        change?.Invoke(members);
        return JsonSerializer.Serialize(members);
    }

    /// <summary>The members of an accepted item's report, in the order Lean writes them (by name).</summary>
    /// <returns>The members.</returns>
    public static Dictionary<string, object?> ReportMembers()
    {
        return new Dictionary<string, object?>
        {
            ["axioms"] = new[] { "propext" },
            ["challenge"] = new Dictionary<string, long> { ["heartbeats"] = 1200, ["nanos"] = 3_000_000 },
            ["challenge_kind"] = "theorem",
            ["challenge_type_hash"] = 1234567890123456789UL,
            ["format"] = ProofLeanReport.FORMAT,
            ["kind"] = "theorem",
            ["lean"] = "4.36.0",
            ["name"] = "add_zero_eq",
            ["native_axioms"] = Array.Empty<string>(),
            ["nonce"] = NONCE,
            ["same_type"] = true,
            ["solution"] = new Dictionary<string, long> { ["heartbeats"] = 45678, ["nanos"] = 9_000_000 },
            ["type_hash"] = 1234567890123456789UL,
            ["value_hash"] = 18446744073709551615UL
        };
    }

    /// <summary>The report's message, at the report command's place.</summary>
    /// <param name="change">Changes the report's members before they are written.</param>
    /// <returns>The line.</returns>
    public static string Report(Action<Dictionary<string, object?>>? change = null)
    {
        return Message("information", REPORT_LINE, 0, ReportText(change));
    }

    /// <summary>Reads lines as the runner hands them on.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>What was read.</returns>
    public static ProofLeanOutput Read(params string[] lines)
    {
        var output = new ProofLeanOutput(REPORT_LINE);
        foreach (var line in lines)
            output.Line(line);

        return output;
    }

    /// <summary>A process that ended by itself.</summary>
    /// <param name="code">Its exit code.</param>
    /// <returns>How it ended.</returns>
    public static ProofProcessResult Exited(int code)
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = code, Seconds = 4.5, PeakMemory = 1L << 30 };
    }

    /// <summary>A process that ended otherwise.</summary>
    /// <param name="ending">How.</param>
    /// <returns>How it ended.</returns>
    public static ProofProcessResult Ended(ProofProcessEnding ending)
    {
        return new ProofProcessResult { Ending = ending, ExitCode = ending == ProofProcessEnding.Exited ? 0 : null, Signal = ending == ProofProcessEnding.Signaled ? 11 : null };
    }

    #endregion
}
