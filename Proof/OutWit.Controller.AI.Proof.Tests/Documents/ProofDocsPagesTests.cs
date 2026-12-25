using System.Globalization;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The pages a lab starts from, held to the code: every table that names a document, a type, an
/// option, a limit, a list or an example file is read from the page and each cell held to what it
/// states. A number moved in the code, or a word added to a list, fails here until the page says it.
/// The links of the pages, the words they explain and their examples are held by the tests of
/// <c>Docs/</c>.
/// </summary>
[TestFixture]
public sealed class ProofDocsPagesTests
{
    #region Constants

    private const string APPLICATION = "Proof/OutWit.Controller.AI.Proof/docs/application.md";
    private const string CAPABILITIES = "Proof/OutWit.Controller.AI.Proof/docs/capabilities.md";
    private const string DOCS = "Proof/OutWit.Controller.AI.Proof/docs";
    private const string REPOSITORY = "https://github.com/OmnibusCloud/Controllers/blob/main/";

    #endregion

    #region Application Tests

    [Test]
    public void TheDocumentsTableNamesTheVariablesAndTheirSchemasTest()
    {
        var rows = Table(Read(APPLICATION), "### The documents");
        var documents = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["results"] = ProofDocumentWords.RESULTS, ["report"] = ProofDocumentWords.REPORT, ["integrity"] = ProofDocumentWords.INTEGRITY, ["provenance"] = ProofDocumentWords.PROVENANCE
        };

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => Code(row[0])), Is.EqualTo(documents.Keys), "the variables of a check run");
            foreach (var row in rows)
            {
                var schema = ProofDocumentRun.OUTPUTS[documents[Code(row[0])]];
                Assert.That(row[2], Does.StartWith($"[`{schema}`]({REPOSITORY}{DOCS}/{schema})"), Code(row[0]));
            }
        });
    }

    [Test]
    public void TheJobDocumentsTableIsWhatThePackagePublishesTest()
    {
        var rows = Table(Read(APPLICATION), "### The request as a document");
        var published = typeof(ProofCheckOptionsData).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributesData()
                .Where(attribute => attribute.AttributeType.FullName == "OutWit.Cloud.Documents.JobDocumentContractAttribute")
                .Select(attribute => $"`{attribute.ConstructorArguments[0].Value}` (`{type.Name}`)"))
            .ToList();

        Assert.That(rows.Select(row => row[0]), Is.EquivalentTo(published));
    }

    [Test]
    public void TheExamplesTableNamesTheExamplesTest()
    {
        var rows = Table(Read(APPLICATION), "### The example files");
        var files = Directory.GetFiles(Path.Combine(ProofTestPaths.SolutionRoot(), DOCS, "examples")).Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => Code(row[0])).Order(StringComparer.Ordinal), Is.EqualTo(files));
            foreach (var row in rows)
                Assert.That(row[0], Is.EqualTo($"[`{Code(row[0])}`]({REPOSITORY}{DOCS}/examples/{Code(row[0])})"), "each file by its address");
        });
    }

    #endregion

    #region Capabilities Tests

    [Test]
    public void TheCheckOptionsTableIsTheRulesTest()
    {
        var rows = Table(Read(CAPABILITIES), "`proof.checkOptions@1` (`ProofCheckOptionsData`):");
        var defaults = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData());
        var axioms = string.Join(", ", defaults.PermittedAxioms.Select(axiom => $"`{axiom}`"));

        Assert.That(rows, Is.EqualTo(new[]
        {
            new[] { "`Profile`", "`profile`", "", $"`{defaults.Profile}`", "" },
            new[] { "`MaxHeartbeats`", "`max_heartbeats`", "1", Number(defaults.MaxHeartbeats), Number(ProofCheckOptionsRules.MAX_HEARTBEATS) },
            new[] { "`HardCapSeconds`", "`hard_cap_s`", "1", Number(defaults.HardCapSeconds), Number(ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS) },
            new[] { "`PermittedAxioms`", "`permitted_axioms`", "none", axioms, $"{ProofAxiomPolicyRules.MAX_AXIOMS} names" },
            new[] { "`AllowNative`", "`allow_native`", "", "false", "" },
            new[] { "`Confirm`", "`confirm`", "", $"`{ProofRunWords.ALL}`", "" },
            new[] { "`ConfirmRate`", "`confirm_rate`", Plain(ProofCheckOptionsRules.MIN_RATE), Plain(defaults.ConfirmRate), Plain(ProofCheckOptionsRules.MAX_RATE) },
            new[] { "`RecheckRate`", "`recheck_rate`", Plain(ProofCheckOptionsRules.MIN_RATE), Plain(defaults.RecheckRate), Plain(ProofCheckOptionsRules.MAX_RATE) }
        }));
    }

    [Test]
    public void TheReplayOptionsTableIsTheRulesTest()
    {
        var rows = Table(Read(CAPABILITIES), "`proof.replayOptions@1` (`ProofReplayOptionsData`):");
        var axioms = string.Join(", ", ProofAxioms.Canonical(ProofAxioms.STANDARD).Select(axiom => $"`{axiom}`"));

        Assert.That(rows, Is.EqualTo(new[]
        {
            new[] { "`Stages`", "`stages`", "", $"`{ProofRunWords.FULL}`", "" },
            new[] { "`PermittedAxioms`", "`permitted_axioms`", "none", axioms, $"{ProofAxiomPolicyRules.MAX_AXIOMS} names" },
            new[] { "`AllowNative`", "`allow_native`", "", "false", "" },
            new[] { "`MemoryCapMb`", "`memory_cap_mb`", "0", "0", Number(ProofReplayOptionsRules.MAX_MEMORY_CAP_MB) },
            new[] { "`WallCapMinutes`", "`wall_cap_min`", "0", "0", Number(ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES) }
        }));
    }

    [Test]
    public void TheLimitsTableIsTheModelsConstantsTest()
    {
        var limits = Table(Read(CAPABILITIES), "## 6. The limits").ToDictionary(row => row[0], row => row[1], StringComparer.Ordinal);

        Assert.That(limits, Is.EqualTo(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Items of a check set"] = Number(ProofInputLimits.ITEMS),
            ["A check set"] = $"{ProofInputLimits.ITEM_SET_BYTES >> 30} GiB",
            ["A line of a check set"] = Mebibytes(ProofInputLimits.ITEM_LINE_BYTES),
            ["An item's id"] = $"1 to {ProofInputLimits.ID_CHARACTERS} of `A-Z a-z 0-9 . _ -`",
            ["An item's challenge"] = $"{ProofLangLimits.CHALLENGE_BYTES / 1024} KiB of UTF-8",
            ["An item's solution"] = $"{ProofLangLimits.SOLUTION_BYTES / 1024} KiB of UTF-8",
            ["An item's open entries"] = $"{ProofInputLimits.OPEN_ENTRIES}, each {Number(ProofLangLimits.OPEN_BYTES)} bytes",
            ["An item's tags"] = $"{ProofInputLimits.TAGS_CHARACTERS} characters",
            ["A replay's export"] = $"{ProofExportLimits.EXPORT_BYTES >> 30} GiB of NDJSON, {Number(ProofExportLimits.EXPORT_LINES)} lines",
            ["A line of an export"] = Mebibytes(ProofExportLimits.LINE_BYTES),
            ["A number literal of an export"] = $"{Number(ProofExportLimits.LITERAL_DIGITS)} digits",
            ["A term of an export"] = $"{Number(ProofExportLimits.TERM_DEPTH)} deep",
            ["JSON nesting of an export's line"] = Number(ProofExportLimits.JSON_DEPTH),
            ["Entries the repeated-entry rule covers"] = Number(ProofExportLimits.DUPLICATE_ENTRIES),
            ["A compiled form"] = $"{Number(ProofInputLimits.COMPILED_MODULES)} modules, {ProofInputLimits.COMPILED_BYTES >> 30} GiB",
            ["A replay's challenge"] = $"{ProofInputLimits.CHALLENGE_MODULES} modules of {ProofLangLimits.MODULE_BYTES / 1024} KiB each",
            ["A replay's main theorems"] = $"{ProofExportLimits.THEOREMS}, each name {Number(ProofExportLimits.THEOREM_NAME_BYTES)} bytes",
            ["A challenge's `maxHeartbeats`"] = Number(ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING),
            ["A challenge's thread stack"] = $"{Number(ProofInputLimits.THREAD_STACK_KB)} KB",
            ["An item's process tree, and a challenge's"] = $"{ProofPackageTaskCheck.MEMORY_CAP >> 30} GiB of memory",
            ["An item's or a challenge's export, in a `check`"] = $"{ProofLeanExportRequest.DEFAULT_CAP >> 30} GiB of NDJSON, {ProofLeanExportRequest.DEFAULT_WALL_CAP.TotalMinutes:0} minutes",
            ["A challenge's elaboration, in a `check`"] = $"{ProofChallengeRequest.DEFAULT_HARD_CAP.TotalMinutes:0} minutes",
            ["A confirmation"] = $"{ProofConfirmRequest.DEFAULT_WALL_CAP.TotalMinutes:0} minutes",
            ["A challenge's elaboration and export, in a `replay`"] = $"{ProofChallengeTaskReplay.DEFAULT_WALL_CAP.TotalHours:0} hour, or the job's own caps",
            ["A compiled form's export, and a batch of its modules"] = $"{ProofCompiledTask<object>.DEFAULT_WALL_CAP.TotalHours:0} hours, or the job's own caps",
            // The server's own setting, which nothing here can read.
            ["What a machine uploads"] = "kept by the server for 7 days from the machine's answer (application.md, *How long a run may take*)"
        }));
    }

    [Test]
    public void TheWordsTableNamesEveryListOnceInTheirOrderTest()
    {
        var rows = Table(Read(CAPABILITIES), "## 8. The words");

        Assert.That(rows.SelectMany(row => Codes(row[0])), Is.EqualTo(ProofCapabilitiesWriter.WORDS.Select(list => list.Name)));
    }

    #endregion

    #region Tools

    private static string Read(string page)
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), page)).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>The rows of the first table after a heading or a line, each as its cells, the header and its rule left out.</summary>
    private static List<string[]> Table(string page, string after)
    {
        var start = page.IndexOf(after, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), $"the page has no '{after}'");
        var lines = page[start..].Split('\n').SkipWhile(line => !line.StartsWith('|')).TakeWhile(line => line.StartsWith('|')).Skip(2);
        return [.. lines.Select(line => line.Trim('|').Split('|').Select(cell => cell.Trim()).ToArray())];
    }

    private static string Code(string cell)
    {
        return Codes(cell).First();
    }

    private static IEnumerable<string> Codes(string cell)
    {
        return Regex.Matches(cell, "`([^`]+)`").Select(match => match.Groups[1].Value);
    }

    private static string Number(long value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static string Mebibytes(long bytes)
    {
        return $"{bytes >> 20} MiB";
    }

    private static string Plain(double value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    #endregion
}
