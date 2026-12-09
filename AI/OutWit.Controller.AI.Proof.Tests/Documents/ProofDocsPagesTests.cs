using System.Globalization;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The pages a lab starts from, held to the code: every table that names a document, a type, an
/// option, a limit, a list or an alarm is read from the page and each cell held to what it states,
/// and every file a page links to beside it exists. A number moved in the code, or a word added to a
/// list, fails here until the page says it.
/// </summary>
[TestFixture]
public sealed class ProofDocsPagesTests
{
    #region Constants

    private const string APPLICATION = "AI/OutWit.Controller.AI.Proof/docs/application.md";
    private const string CAPABILITIES = "AI/OutWit.Controller.AI.Proof/docs/capabilities.md";
    private const string DOCS = "AI/OutWit.Controller.AI.Proof/docs";

    /// <summary>A link of markdown, its target named.</summary>
    private const string LINK = @"\]\((?<target>[^)\s]+)\)";

    #endregion

    #region Application Tests

    [Test]
    public void TheDocumentsTableNamesEverySchemaTest()
    {
        var rows = Table(Read(APPLICATION), "## 2. The documents");

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => Code(row[0])), Is.EqualTo(ProofDocumentRun.OUTPUTS.Keys));
            foreach (var row in rows)
                Assert.That(row[1], Is.EqualTo($"[`{ProofDocumentRun.OUTPUTS[Code(row[0])]}`]({ProofDocumentRun.OUTPUTS[Code(row[0])]})"), Code(row[0]));
        });
    }

    [Test]
    public void TheJobDocumentsTableIsWhatThePackagePublishesTest()
    {
        var rows = Table(Read(APPLICATION), "## 6. The job documents");
        var published = typeof(ProofCheckOptionsData).Assembly.GetTypes()
            .SelectMany(type => type.GetCustomAttributesData()
                .Where(attribute => attribute.AttributeType.FullName == "OutWit.Cloud.Documents.JobDocumentContractAttribute")
                .Select(attribute => $"`{attribute.ConstructorArguments[0].Value}` (`{type.Name}`)"))
            .ToList();

        Assert.That(rows.Select(row => row[0]), Is.EquivalentTo(published));
    }

    [Test]
    public void TheAlarmsTableIsTheListOfAlarmsTest()
    {
        var rows = Table(Read(APPLICATION), "## 5. When a run is alarming");

        Assert.That(rows.SelectMany(row => Codes(row[0])), Is.EqualTo(ProofRunWords.ALARMS));
    }

    [Test]
    public void TheExamplesTableNamesTheExamplesTest()
    {
        var rows = Table(Read(APPLICATION), "## 7. The examples");
        var files = Directory.GetFiles(Path.Combine(ProofTestPaths.SolutionRoot(), DOCS, "examples")).Select(Path.GetFileName).Order(StringComparer.Ordinal);

        Assert.That(rows.Select(row => Code(row[0])).Order(StringComparer.Ordinal), Is.EqualTo(files));
    }

    [TestCase(APPLICATION)]
    [TestCase(CAPABILITIES)]
    public void EveryFileAPageLinksToBesideItExistsTest(string page)
    {
        var links = Regex.Matches(Read(page), LINK).Select(match => match.Groups["target"].Value).Where(target => !target.StartsWith("http", StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(links, Is.Not.Empty);
            foreach (var link in links)
                Assert.That(File.Exists(Path.Combine(ProofTestPaths.SolutionRoot(), DOCS, link)), Is.True, link);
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
        var limits = Table(Read(CAPABILITIES), "## 4. The limits").ToDictionary(row => row[0], row => row[1], StringComparer.Ordinal);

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
            ["A challenge's thread stack"] = $"{Number(ProofInputLimits.THREAD_STACK_KB)} KB"
        }));
    }

    [Test]
    public void TheWordsTableNamesEveryListOnceInTheirOrderTest()
    {
        var rows = Table(Read(CAPABILITIES), "## 6. The words");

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
