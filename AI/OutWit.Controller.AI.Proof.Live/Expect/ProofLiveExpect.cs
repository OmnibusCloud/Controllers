using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Commands;
using OutWit.Controller.AI.Proof.Live.Documents;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model;
using static OutWit.Controller.AI.Proof.Live.Documents.ProofLiveJson;

namespace OutWit.Controller.AI.Proof.Live.Expect;

/// <summary>
/// <c>expect</c>: holds a folder that <c>run</c>, <c>replay</c>, <c>fetch</c> or a preflight wrote to
/// what a kit expects of it (<see cref="ProofLiveExpected"/>), with nothing but the folder: a run's
/// or a replay's four documents are first held as <c>run</c> holds them (each to its schema, the
/// four to each other, every value to the rule that names no machine) and summarised; then every
/// expectation is compared, verdict for verdict and outcome for outcome, and every difference is
/// printed with its place. Any difference makes the exit code 4.
/// </summary>
internal sealed class ProofLiveExpect
{
    #region Constants

    /// <summary>The most differences printed.</summary>
    public const int SHOWN_DIFFERENCES = 50;

    #endregion

    #region Fields

    private readonly TextWriter m_output;
    private readonly ProofLiveLeaks m_leaks;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule of what no document may name.</param>
    public ProofLiveExpect(TextWriter output, ProofLiveLeaks leaks)
    {
        m_output = output;
        m_leaks = leaks;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds a folder to a kit's expectations.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="expectedPath">The kit's <c>EXPECTED.json</c>.</param>
    /// <returns>0 when everything holds as expected; 4 on any difference; 1 when the documents do not hold; 3 when they name a machine or raise an alarm the kit does not expect; 2 when the folder or the file cannot be read.</returns>
    public int Run(string folder, string expectedPath)
    {
        string text;
        try
        {
            text = File.ReadAllText(expectedPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            m_output.WriteLine($"the kit's expectations cannot be read ({exception.GetType().Name})");
            return ProofLiveExitCodes.USAGE;
        }

        var expected = ProofLiveExpected.Parse(text, out var error);
        if (expected == null)
        {
            m_output.WriteLine($"{Path.GetFileName(expectedPath)} is refused: {error}");
            return ProofLiveExitCodes.USAGE;
        }

        return expected.Kind is ProofLiveExpected.PREFLIGHT_CHECK or ProofLiveExpected.PREFLIGHT_REPLAY ? Preflight(folder, expected) : Documents(folder, expected);
    }

    #endregion

    #region Tools

    private int Documents(string folder, ProofLiveExpected expected)
    {
        var documents = expected.Kind == ProofLiveExpected.CHECK ? ProofLiveDocuments.RUN : ProofLiveDocuments.REPLAY;
        if (!ReferenceEquals(ProofLiveDocuments.Of(folder), documents))
        {
            m_output.WriteLine($"the folder {folder} holds no {(expected.Kind == ProofLiveExpected.CHECK ? "run's results" : "replay's certificate")}");
            return ProofLiveExitCodes.USAGE;
        }

        var verdict = new ProofLiveFolderCheck(m_output, m_leaks).Check(folder, documents);
        IReadOnlyList<string> alarms = verdict.Missing.Count > 0 ? []
            : verdict.IsReplay ? new ProofLiveReplaySummary(m_output).Print(folder) : new ProofLiveCheckSummary(m_output).Print(folder);

        var differences = new List<string>();
        var integrity = Read(Path.Combine(folder, ProofLiveDocuments.INTEGRITY.File)) ?? default;
        if (verdict.IsReplay)
            CompareCertificate(Read(Path.Combine(folder, ProofLiveDocuments.CERTIFICATE.File)) ?? default, expected, differences);
        else
            CompareRows(Path.Combine(folder, ProofLiveDocuments.RESULTS.File), expected, differences);

        if (expected.Alarms is { } wanted)
            CompareSet("the alarms", wanted, Strings(integrity, "alarms"), differences);

        return End(differences, verdict.Holds, verdict.Leaks.Count, alarms.Count > 0 && expected.Alarms == null);
    }

    private int Preflight(string folder, ProofLiveExpected expected)
    {
        var path = Path.Combine(folder, ProofLiveFolder.PREFLIGHT_FILE);
        if (Read(path) is not { } file)
        {
            m_output.WriteLine($"the folder {folder} holds no {ProofLiveFolder.PREFLIGHT_FILE} (preflight and replay-preflight save it with --out)");
            return ProofLiveExitCodes.USAGE;
        }

        var leaks = m_leaks.FindInFile(path, false);
        foreach (var leak in leaks)
            m_output.WriteLine($"{ProofLiveGuard.LOUD}LEAK: {leak}");

        var kind = expected.Kind == ProofLiveExpected.PREFLIGHT_CHECK ? ProofLivePreflightFile.CHECK : ProofLivePreflightFile.REPLAY;
        var differences = new List<string>();
        if (Text(file, "schema") != ProofLivePreflightFile.SCHEMA || Text(file, "kind") != kind)
            differences.Add($"the preflight is {Text(file, "schema")} of {Text(file, "kind")}, where the kit expects {ProofLivePreflightFile.SCHEMA} of {kind}");

        var value = At(file, "value");
        var want = expected.Preflight;
        if (want.ValueKind == JsonValueKind.Object)
        {
            if (want.TryGetProperty("runnable", out var runnable) && Text(value, "runnable") != runnable.GetRawText())
                differences.Add($"runnable: the kit expects {runnable.GetRawText()}, the preflight says {Text(value, "runnable")}");

            if (want.TryGetProperty("option_problems", out var problems) && Strings(value, "optionProblems").Count != problems.GetInt32())
                differences.Add($"option problems: the kit expects {problems.GetInt32()}, the preflight has {Strings(value, "optionProblems").Count}");

            if (want.TryGetProperty("refusals", out var refusals))
                CompareRefusals(value, refusals, differences);

            if (want.TryGetProperty("challenge_refusals", out var codes))
            {
                var got = At(value, "challengeRefusals").ValueKind == JsonValueKind.Array ? At(value, "challengeRefusals").EnumerateArray().Select(refusal => Text(refusal, "code")).ToList() : [];
                var wanted = codes.EnumerateArray().Select(code => code.GetString() ?? "").ToList();
                if (!got.SequenceEqual(wanted, StringComparer.Ordinal))
                    differences.Add($"the challenge's refusals: the kit expects [{string.Join(", ", wanted)}], the preflight has [{string.Join(", ", got)}]");
            }
        }

        return End(differences, holds: true, leaks.Count, alarming: false);
    }

    /// <summary>Every row's word and what it counts against the kit's items, the rows in all, and what every acceptance counts.</summary>
    private static void CompareRows(string path, ProofLiveExpected expected, List<string> differences)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var rows = 0;
        try
        {
            foreach (var row in Rows(path))
            {
                rows++;
                var id = Text(row, "id");
                var outcome = ProofLiveCheckSummary.Outcome(row);
                var counted = Text(row, "counted");
                if (expected.AcceptedCounted is { } word && outcome == ProofResultWords.ACCEPTED && counted != word)
                    differences.Add($"row {Text(row, "index")} ({id}): accepted and counted {counted}, where the kit expects every acceptance counted {word}");

                if (expected.Items == null || !seen.Add(id))
                    continue;

                if (!expected.Items.TryGetValue(id, out var item))
                {
                    differences.Add($"row {Text(row, "index")} ({id}): {outcome}, an item the kit does not expect");
                    continue;
                }

                if (item.Outcome is { } outcomes && !outcomes.Contains(outcome, StringComparer.Ordinal))
                    differences.Add($"row {Text(row, "index")} ({id}): {outcome}, where the kit expects {string.Join(" or ", outcomes)}");

                if (item.Counted is { } counts && !counts.Contains(counted, StringComparer.Ordinal))
                    differences.Add($"row {Text(row, "index")} ({id}): counted {counted}, where the kit expects {string.Join(" or ", counts)}");
            }
        }
        catch (JsonException)
        {
            differences.Add("a row of the results is not one JSON value");
        }

        if (expected.Rows is { } count && rows != count)
            differences.Add($"the results have {rows} row(s), where the kit expects {count}");

        foreach (var id in expected.Items?.Keys.Where(id => !seen.Contains(id)) ?? [])
            differences.Add($"the kit's item {id} has no row");
    }

    private static void CompareCertificate(JsonElement certificate, ProofLiveExpected expected, List<string> differences)
    {
        foreach (var (name, want) in expected.Certificate ?? [])
        {
            var path = ProofLiveExpected.CERTIFICATE_MEMBERS[name];
            var value = name == "refusal" && At(certificate, "refusal").ValueKind == JsonValueKind.Null ? null : Text(certificate, path);
            if (!string.Equals(value, want, StringComparison.Ordinal))
                differences.Add($"the certificate's {name}: the kit expects {want ?? "null"}, the certificate says {value ?? "null"}");
        }
    }

    private static void CompareRefusals(JsonElement value, JsonElement refusals, List<string> differences)
    {
        var got = new Dictionary<string, string>(StringComparer.Ordinal);
        if (At(value, "refusals").ValueKind == JsonValueKind.Array)
        {
            foreach (var refusal in At(value, "refusals").EnumerateArray())
                got.TryAdd(Text(refusal, "id"), Text(refusal, "code"));
        }

        foreach (var refusal in refusals.EnumerateObject())
        {
            var code = got.GetValueOrDefault(refusal.Name);
            if (code != refusal.Value.GetString())
                differences.Add($"the refusal of {refusal.Name}: the kit expects {refusal.Value.GetString()}, the preflight has {code ?? "none"}");
        }

        foreach (var id in got.Keys.Where(id => !refusals.TryGetProperty(id, out _)))
            differences.Add($"the refusal of {id} ({got[id]}): the kit expects none");
    }

    private static void CompareSet(string what, IReadOnlyList<string> wanted, IReadOnlyList<string> got, List<string> differences)
    {
        var missing = wanted.Except(got, StringComparer.Ordinal).ToList();
        var extra = got.Except(wanted, StringComparer.Ordinal).ToList();
        if (missing.Count > 0 || extra.Count > 0)
            differences.Add($"{what}: the kit expects [{string.Join(", ", wanted)}], the documents have [{string.Join(", ", got)}]");
    }

    private int End(List<string> differences, bool holds, int leaks, bool alarming)
    {
        foreach (var difference in differences.Take(SHOWN_DIFFERENCES))
            m_output.WriteLine($"{ProofLiveGuard.LOUD}DIFFERS: {difference}");

        if (differences.Count > SHOWN_DIFFERENCES)
            m_output.WriteLine($"{ProofLiveGuard.LOUD}DIFFERS: and {differences.Count - SHOWN_DIFFERENCES} more");

        if (differences.Count > 0)
        {
            m_output.WriteLine($"{ProofLiveGuard.LOUD}expect   : DIFFERS: {differences.Count} difference(s) from the kit");
            return ProofLiveExitCodes.DIFFER;
        }

        if (!holds)
        {
            m_output.WriteLine($"{ProofLiveGuard.LOUD}expect   : as the kit expects, but the documents do not hold (above)");
            return ProofLiveExitCodes.FAILED;
        }

        if (leaks > 0 || alarming)
        {
            m_output.WriteLine($"{ProofLiveGuard.LOUD}expect   : as the kit expects, but {(leaks > 0 ? "a document names a machine, a node or a path" : "the run raises alarms the kit does not state")}");
            return ProofLiveExitCodes.ALARM;
        }

        m_output.WriteLine("expect   : OK: everything is as the kit expects");
        return ProofLiveExitCodes.OK;
    }

    #endregion
}
