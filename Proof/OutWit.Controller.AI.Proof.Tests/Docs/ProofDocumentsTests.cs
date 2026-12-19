using System.Reflection;
using System.Text.RegularExpressions;
using MemoryPack;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Documents;

namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// The documents an application author reads, held to the code: the version lines to the three
/// project files, the root README's rows of Proof to what is and is not published, the option tables
/// of the application page to the options' rules and their sentences, the ends of a job to the
/// controller's sentences, the tables of the preflights and the diagnostics to their types, the
/// model package to what the page says it is, and the machines a page names to the memory the
/// activities require. A number moved in the code, a member added to a type or a version moved
/// fails here until the document says it.
/// </summary>
[TestFixture]
public sealed class ProofDocumentsTests
{
    #region Constants

    private const string CONTROLLER_PROJECT = "Proof/OutWit.Controller.AI.Proof/OutWit.Controller.AI.Proof.csproj";
    private const string MODEL_PROJECT = "Proof/OutWit.Controller.AI.Proof.Model/OutWit.Controller.AI.Proof.Model.csproj";
    private const string SCRIPTS_PROJECT = "Proof/OutWit.Controller.AI.Proof.Scripts/OutWit.Controller.AI.Proof.Scripts.csproj";
    private const string MODEL_PROPS = "Build/OutWit.Controller.Model.props";

    private const string APPLICATION = "Proof/OutWit.Controller.AI.Proof/docs/application.md";
    private const string CAPABILITIES = "Proof/OutWit.Controller.AI.Proof/docs/capabilities.md";
    private const string README = "Proof/OutWit.Controller.AI.Proof/README.md";
    private const string MODEL_README = "Proof/OutWit.Controller.AI.Proof.Model/README.md";
    private const string SCRIPTS_README = "Proof/OutWit.Controller.AI.Proof.Scripts/README.md";
    private const string ROOT_README = "README.md";
    private const string INTEGRITY_SCHEMA = "Proof/OutWit.Controller.AI.Proof/docs/proof-integrity.schema.json";
    private const string RUN_FAULTS = "Proof/OutWit.Controller.AI.Proof/Settlement/ProofRunFaults.cs";

    private const long MIB = 1L << 20;

    #endregion

    #region Version Tests

    [Test]
    public void VersionLinesAreTheProjectsTest()
    {
        var controller = ProjectVersion(CONTROLLER_PROJECT);
        var model = ProjectVersion(MODEL_PROJECT);
        var scripts = ProjectVersion(SCRIPTS_PROJECT);

        Assert.Multiple(() =>
        {
            Assert.That(controller, Is.EqualTo(ControllerBuildInfo.VERSION), "the version the controller is built with is the project's");
            AssertLine(APPLICATION, "^Written for \\*\\*Proof (?<c>[0-9][^*]*)\\*\\* \\(with Proof\\.Model (?<m>[0-9][^ ]*) and Proof\\.Scripts (?<s>[0-9][^)]*)\\)", ("c", controller), ("m", model), ("s", scripts));
            AssertLine(README, "^\\*\\*Status: (?<c>[0-9][^,*]*),", ("c", controller));
            AssertLine(MODEL_README, "This page describes \\*\\*(?<m>[0-9][^*]*)\\*\\*", ("m", model));
            AssertLine(SCRIPTS_README, "^\\*\\*Status: (?<s>[0-9][^,*]*),", ("s", scripts));
        });
    }

    [Test]
    public void EachReadmeNamesItsVersionOnceTest()
    {
        var versions = new[] { (README, ProjectVersion(CONTROLLER_PROJECT)), (MODEL_README, ProjectVersion(MODEL_PROJECT)), (SCRIPTS_README, ProjectVersion(SCRIPTS_PROJECT)) };

        Assert.Multiple(() =>
        {
            foreach (var (readme, version) in versions)
            {
                var text = ProofMarkdown.Read(readme);
                Assert.That(Regex.Matches(text, $"(?<![0-9.]){Regex.Escape(version)}(?![0-9])").Count, Is.EqualTo(1), $"{readme} names its own version in its version line alone");
                Assert.That(Regex.Matches(text, "(?<![0-9.v])1\\.0\\.[0-9]+(?![0-9])").Count, Is.EqualTo(1), $"{readme} names no version of Proof's packages beside its version line");
            }
        });
    }

    [Test]
    public void TheRootReadmeNamesProofsPackagesAsNotPublishedTest()
    {
        var packages = ProofMarkdown.Table(ProofMarkdown.Read(ROOT_README), "## Published controllers");

        Assert.Multiple(() =>
        {
            foreach (var package in new[] { "OutWit.Controller.AI.Proof", "OutWit.Controller.AI.Proof.Model", "OutWit.Controller.AI.Proof.Scripts" })
            {
                var rows = packages.Rows.Where(row => ProofMarkdown.Codes(row[0]).FirstOrDefault() == package).ToList();
                Assert.That(rows, Has.Count.EqualTo(1), $"{ROOT_README}: a row of {package}");
                if (rows.Count != 1)
                    continue;

                Assert.That(rows[0][0], Does.StartWith($"`{package}` ([`Proof/`](Proof/{package}/))"), $"{ROOT_README}: the row of {package} links to its folder and to no package page");
                Assert.That(rows[0][1], Is.EqualTo("built; on the test server; not yet on nuget.org"), $"{ROOT_README}: the status of {package}");
                Assert.That(rows[0][3], Is.Not.Empty, $"{ROOT_README}: what {package} is");
            }
        });
    }

    #endregion

    #region Option Tests

    [Test]
    public void TheCheckOptionTableIsTheRulesAndTheirSentencesTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "### The options of a check");
        var defaults = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData());
        var axioms = string.Join(", ", defaults.PermittedAxioms.Select(axiom => $"`{axiom}`"));

        var expected = new Dictionary<string, string[]>
        {
            ["Profile"] = ["`profile`", "", "the controller's profile", $"`{ProofCheckOptionsRules.DEFAULT_PROFILE}`", "", $"`{ProofPlanOptions.PROFILE_PROBLEM}`"],
            ["MaxHeartbeats"] = ["`max_heartbeats`", "1", "the default", Number(defaults.MaxHeartbeats), Number(ProofCheckOptionsRules.MAX_HEARTBEATS), $"`{Check(new ProofCheckOptionsData { MaxHeartbeats = -1 })}`"],
            ["HardCapSeconds"] = ["`hard_cap_s`", "1", "the default", Number(defaults.HardCapSeconds), Number(ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS), $"`{Check(new ProofCheckOptionsData { HardCapSeconds = -1 })}`"],
            ["PermittedAxioms"] = ["`permitted_axioms`", "", "no axiom permitted", axioms, $"{ProofAxiomPolicyRules.MAX_AXIOMS} names", $"`{ProofAxiomPolicyRules.PROBLEM}`"],
            ["AllowNative"] = ["`allow_native`", "", "", "false", "", ""],
            ["Confirm"] = ["`confirm`", "", "`All` (the enum's 0)", $"`{ProofRunWords.ALL}`", "", $"`{Check(new ProofCheckOptionsData { Confirm = (ProofConfirm)7 })}`"],
            ["ConfirmRate"] = ["`confirm_rate`", Plain(ProofCheckOptionsRules.MIN_RATE), "no acceptance confirmed under `sample`: a rate of its own", Plain(ProofCheckOptionsRules.DEFAULT_CONFIRM_RATE), Plain(ProofCheckOptionsRules.MAX_RATE), $"`{Check(new ProofCheckOptionsData { ConfirmRate = -0.5 })}`"],
            ["RecheckRate"] = ["`recheck_rate`", Plain(ProofCheckOptionsRules.MIN_RATE), "nothing checked again by chance: a rate of its own", Plain(ProofCheckOptionsRules.DEFAULT_RECHECK_RATE), Plain(ProofCheckOptionsRules.MAX_RATE), $"`{Check(new ProofCheckOptionsData { RecheckRate = -0.5 })}`"]
        };
        var lacking = ProofPlanOptions.Problems(new ProofCheckOptionsData { PermittedAxioms = ["Witness.axiom"] }).Single();

        Assert.Multiple(() =>
        {
            Assert.That(table.Rows.Select(row => ProofMarkdown.Codes(row[0]).Single()), Is.EquivalentTo(Members<ProofCheckOptionsData>()), "a row for every option, and none beside them");
            foreach (var (option, cells) in expected)
                Assert.That(table.Row($"`{option}`").Skip(1), Is.EqualTo(cells), option);

            Assert.That(ProofCheckOptionsRules.Check(new ProofCheckOptionsData { MaxHeartbeats = 1, HardCapSeconds = 1, ConfirmRate = 0, RecheckRate = 0, PermittedAxioms = [] }), Is.Empty, "the least values are taken");
            Assert.That(ProofMarkdown.Flat(ProofMarkdown.Read(APPLICATION)), Does.Contain($"`{lacking.Replace("'Witness.axiom'", "'<the axiom>'", StringComparison.Ordinal)}`"), "the sentence of an axiom the profile lacks");
        });
    }

    [Test]
    public void TheReplayOptionTableIsTheRulesAndTheirSentencesTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var table = ProofMarkdown.Table(page, "### The options of a replay");
        var axioms = string.Join(", ", ProofAxioms.Canonical(ProofAxioms.STANDARD).Select(axiom => $"`{axiom}`"));
        const string COMPUTED = "computed from the export's size, per verification";

        var expected = new Dictionary<string, string[]>
        {
            ["Stages"] = ["`stages`", "", "`Full` (the enum's 0)", $"`{ProofRunWords.FULL}`", "", $"`{Replay(new ProofReplayOptionsData { Stages = (ProofStages)7 })}`"],
            ["PermittedAxioms"] = ["`permitted_axioms`", "", "no axiom permitted", axioms, $"{ProofAxiomPolicyRules.MAX_AXIOMS} names", $"`{ProofAxiomPolicyRules.PROBLEM}`"],
            ["AllowNative"] = ["`allow_native`", "", "", "false", "", $"`{ProofReplayPreflight.NATIVE_REFUSED}`"],
            ["MemoryCapMb"] = ["`memory_cap_mb`", "0", COMPUTED, "0", Number(ProofReplayOptionsRules.MAX_MEMORY_CAP_MB), $"`{Replay(new ProofReplayOptionsData { MemoryCapMb = -1 })}`"],
            ["WallCapMinutes"] = ["`wall_cap_min`", "0", COMPUTED, "0", Number(ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES), $"`{Replay(new ProofReplayOptionsData { WallCapMinutes = -1 })}`"]
        };

        Assert.Multiple(() =>
        {
            Assert.That(table.Rows.Select(row => ProofMarkdown.Codes(row[0]).Single()), Is.EquivalentTo(Members<ProofReplayOptionsData>()), "a row for every option, and none beside them");
            foreach (var (option, cells) in expected)
                Assert.That(table.Row($"`{option}`").Skip(1), Is.EqualTo(cells), option);

            Assert.That(ProofMarkdown.Flat(page), Does.Contain($"(`{ProofReplayPreflight.STAGES_OF_EXPORT}`)"), "the sentence of a fast stage asked of the export form");
        });
    }

    #endregion

    #region Job Tests

    [Test]
    public void AJobEndsWithTheControllersSentencesTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var ends = ProofMarkdown.Table(page, "### How a job ends");
        var folder = Path.Combine(Path.GetTempPath(), $"proof-docs-{Guid.NewGuid():N}");
        string tooLarge;
        try
        {
            using var documents = new ProofSettleDocuments(folder);
            tooLarge = Assert.Throws<InvalidOperationException>(() => documents.EnsureSize(ProofRunDocuments.RESULTS, ProofSettleDocuments.MAX_DOCUMENT_BYTES + 1))!.Message;
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }

        Assert.Multiple(() =>
        {
            Assert.That(Code(ends, "the set has no row"), Is.EqualTo(ProofSplit.EMPTY));
            Assert.That(Code(ends, "an option of a check is out of range"), Is.EqualTo($"The run's options are refused: {Check(new ProofCheckOptionsData { HardCapSeconds = 1_000 })}."));
            Assert.That(Code(ends, "the profile is not the controller's"), Is.EqualTo($"The run's options are refused: {ProofPlanOptions.PROFILE_PROBLEM}."));
            Assert.That(ProofMarkdown.Read(RUN_FAULTS), Does.Contain($"\"{Code(ends, "no machine could work on any item: every package of the items and of the repairs came back with a node's fault")}"));
            Assert.That(Code(ends, "a document passes one blob"), Is.EqualTo(tooLarge));
            Assert.That(ProofReplayPreflight.Refusal(new ProofReplayPreflightData { ManifestProblems = ["A sentence."] }), Does.StartWith(Code(ends, "a replay's preflight refuses the submission")));
            Assert.That(Code(ends, "`ProofPrepareProfile` names another profile"), Is.EqualTo(ProofPlanPreparations.OTHER_PROFILE));
            Assert.That(Code(ends, "`ProofPrepareProfile` finds no machine"), Is.EqualTo(ProofPlanPreparations.NO_MACHINE));
            Assert.That(Code(ends, "`ProofPrepareProfile` on a host that cannot count its machines"), Is.EqualTo(ProofPlanPreparations.UNKNOWN));
        });
    }

    #endregion

    #region Preflight Tests

    [Test]
    public void ThePreflightAndDiagnosticsTablesAreTheirTypesTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var flat = ProofMarkdown.Flat(page);

        Assert.Multiple(() =>
        {
            Assert.That(Fields(page, "### The preflight of a check"), Is.EquivalentTo(Members<ProofCheckPreflightData>()), "a field of the check's preflight for every member, once");
            Assert.That(Fields(page, "### The preflight of a replay"), Is.EquivalentTo(Members<ProofReplayPreflightData>()), "a field of the replay's preflight for every member, once");
            Assert.That(Fields(page, "### The diagnostics"), Is.EquivalentTo(Members<ProofRuntimeDiagnosticsData>()), "a field of the diagnostics for every member, once");
            Assert.That(flat, Does.Contain($"the first {ProofCheckPreflightData.MAX_REFUSALS} refusals in full"));

            foreach (var message in new[] { ProofPreflightReport.EMPTY, ProofPreflightReport.ALL_REFUSED, ProofPreflightReport.TRUNCATED })
                Assert.That(flat, Does.Contain($"`{message}`"), "every fixed sentence of a check's preflight that a page quotes");

            foreach (var member in Members<ProofRefusalData>().Concat(Members<ProofCapData>()))
                Assert.That(flat, Does.Contain($"`{member}`"), $"the member {member}");

            Assert.That(ProofMarkdown.Codes(Fields(page, "### The diagnostics", "`CheckDegree`")).Where(code => code != ProofResultWords.CHECK), Is.EqualTo(ProofResultWords.DEGREE_REASONS), "the reasons of a degree");
        });
    }

    [Test]
    public void TheModelPackageIsWhatThePageSaysTest()
    {
        var props = ProofMarkdown.Read(MODEL_PROPS);
        var framework = Regex.Match(props, "<TargetFramework>(?<f>[^<]+)</TargetFramework>").Groups["f"].Value;
        var shared = Regex.Matches(props, "<PackageReference Include=\"(?<name>OutWit[^\"]+)\" Version=\"(?<version>[^\"]+)\"\\s*/>");
        var own = Regex.Matches(ProofMarkdown.Read(MODEL_PROJECT), "<PackageReference Include=\"(?<name>[^\"]+)\" Version=\"(?<version>[^\"]+)\"\\s*/>");
        var references = shared.Concat(own).Select(match => $"`{match.Groups["name"].Value}` {match.Groups["version"].Value}").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(references, Has.Count.EqualTo(3), "the dependencies of the model package the page names");
            Assert.That(ProofMarkdown.Flat(ProofMarkdown.Read(APPLICATION)), Does.Contain($"The package is built for `{framework}` and depends on {references[0]}, {references[1]} and {references[2]}."));
        });
    }

    #endregion

    #region Machine Tests

    [Test]
    public void TheMachinesTableIsWhatTheActivitiesRequireTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(CAPABILITIES), "## 3. The machines it needs");
        var needs = ProofCapabilities.Of(null).Nodes.ToDictionary(node => node.Activity, node => node.MemoryBytes / MIB);
        var named = new List<string>();

        Assert.Multiple(() =>
        {
            foreach (var row in table.Rows)
            {
                var memory = long.Parse(Regex.Match(row[1], "^(?<n>[0-9,]+) MiB").Groups["n"].Value.Replace(",", "", StringComparison.Ordinal), System.Globalization.CultureInfo.InvariantCulture);
                foreach (var activity in ProofMarkdown.Codes(row[0]).Where(code => code.StartsWith("Proof.", StringComparison.Ordinal)))
                {
                    named.Add(activity);
                    Assert.That(needs, Does.ContainKey(activity), $"{activity} is an activity of a machine");
                    if (needs.TryGetValue(activity, out var need))
                        Assert.That(memory, Is.EqualTo(need), $"what {activity} requires");
                }
            }

            Assert.That(named, Is.EquivalentTo(needs.Keys), "every activity a machine is sent, once");
            Assert.That((ProofNodeNeeds.PROFILE_RAM_MB, ProofNodeNeeds.TOOLCHAIN_RAM_MB), Is.EqualTo((15_360, 4_096)), "the two figures the pages name");
        });
    }

    #endregion

    #region Cut Tests

    [Test]
    public void TheCutOfARunIsThePlansRuleTest()
    {
        var application = ProofMarkdown.Flat(ProofMarkdown.Read(APPLICATION));
        var capabilities = ProofMarkdown.Flat(ProofMarkdown.Read(CAPABILITIES));

        Assert.Multiple(() =>
        {
            Assert.That(application, Does.Contain($"with `F` the taken items divided by {ProofPlanPackages.TARGET_PACKAGES}, rounded up, but {ProofPlanPackages.LEAST_ITEMS} at the least and {ProofPlanPackages.MAX_ITEMS} at the most"));
            Assert.That(application, Does.Contain($"the same rule with `F` the entries times the copies divided by {ProofPlanPackages.TARGET_PACKAGES}, rounded up, and {ProofPlanPackages.LEAST_COPIED} at the least"));
            Assert.That(application, Does.Contain($"at most as many a package as that cut's largest and never more than {ProofPlanGroups.MAX_CONFIRMATIONS}"));
            Assert.That(capabilities, Does.Contain($"the items once a package, at least {ProofPlanPackages.LEAST_ITEMS} a package"));
            Assert.That(capabilities, Does.Contain($"by its entries times its copies, at least {ProofPlanPackages.LEAST_COPIED} a package"));
            Assert.That(capabilities, Does.Contain($"{ProofReplayBatches.MODULES_PER_BATCH_UNKNOWN} modules a batch when the host cannot count them, {Number(ProofReplayBatches.MAX_BATCHES)} batches at the most"));

            // The rule as the pages state it: 126 items once a package are one package; 126 entries copied twice, fifteen.
            Assert.That((ProofPlanPackages.Of(126).Count, ProofPlanPackages.Of(126, 2).Count), Is.EqualTo((1, 126 / ProofPlanPackages.LEAST_COPIED)));
        });
    }

    [Test]
    public void TheFanOutsOfTheDocumentsAreTheRunsTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var application = ProofMarkdown.Flat(page);
        var example = ProofDocumentRun.Parse(ProofMarkdown.Block(page, "integrity")).GetProperty("fan_outs").EnumerateArray()
            .Select(fanOut => (fanOut.GetProperty("round").GetString()!, fanOut.GetProperty("copies").GetInt32()));

        Assert.Multiple(() =>
        {
            Assert.That(ProofFanOut.ALL, Has.Count.EqualTo(9), "the number the pages spell out");
            Assert.That(application, Does.Contain("(nine fan-outs of a check run;"));
            Assert.That(ProofMarkdown.Read(INTEGRITY_SCHEMA), Does.Contain("Those of a check run are always the same nine,"));
            Assert.That(ProofMarkdown.Flat(ProofMarkdown.Read(SCRIPTS_README)), Does.Contain("Nine fan-outs follow one another"));
            Assert.That(example, Is.EqualTo(ProofFanOut.ALL.Select(fanOut => (fanOut.Round, fanOut.Copies))), "the example's integrity document lists a run's fan-outs, in their order");
            Assert.That(application, Does.Contain($"(\"{ProofRunProgress.Sent(ProofFanOut.RECHECKS, 126, ProofPlanPackages.Of(126, ProofFanOut.RECHECKS.Copies).Count)}\")"), "the progress the page quotes");
            Assert.That((ProofFanOut.CHALLENGES.Copies, ProofFanOut.RECHALLENGES.Copies), Is.EqualTo((2, 3)), "a challenge's export is asked of two machines, then of three");
            Assert.That(application, Does.Contain($"the profile's import has {ProofPoolOptions.DEFAULT_IMPORT_CAP.TotalMinutes} minutes"));
            Assert.That(ProofMarkdown.Flat(ProofMarkdown.Read(CAPABILITIES)), Does.Contain($"none of the three measurements takes more than {ProofBenchmarkCheck.BUDGET.TotalMinutes} minutes"));
        });
    }

    #endregion

    #region Tools

    /// <summary>The members of a wire type of the model package.</summary>
    private static List<string> Members<T>()
    {
        return [.. typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(property => property.GetCustomAttribute<MemoryPackOrderAttribute>() != null).Select(property => property.Name)];
    }

    /// <summary>The members a field table under a heading names in its first column.</summary>
    private static List<string> Fields(string page, string heading)
    {
        return [.. ProofMarkdown.Table(page, heading).Column(0).SelectMany(ProofMarkdown.Codes)];
    }

    /// <summary>The second cell of the row of a field table whose first cell names a member.</summary>
    private static string Fields(string page, string heading, string member)
    {
        return ProofMarkdown.Table(page, heading).Rows.Single(row => row[0].Contains(member, StringComparison.Ordinal))[1];
    }

    /// <summary>The one code span of the second cell of a row.</summary>
    private static string Code(ProofMarkdownTable table, string when)
    {
        return ProofMarkdown.Codes(table.Row(when)[1]).First();
    }

    /// <summary>The sentence a check option out of range is refused with, the only one of the options.</summary>
    private static string Check(ProofCheckOptionsData options)
    {
        return ProofCheckOptionsRules.Check(options).Single();
    }

    /// <summary>The sentence a replay option out of range is refused with, the only one of the options.</summary>
    private static string Replay(ProofReplayOptionsData options)
    {
        return ProofReplayOptionsRules.Check(options).Single();
    }

    private static string Number(long number)
    {
        return ProofMarkdown.Number(number);
    }

    private static string Plain(double number)
    {
        return ProofMarkdown.Plain(number);
    }

    /// <summary>The version a project file states.</summary>
    private static string ProjectVersion(string project)
    {
        var version = Regex.Match(ProofMarkdown.Read(project), "<Version>(?<v>[^<]+)</Version>");
        Assert.That(version.Success, Is.True, $"{project} states its version");
        return version.Groups["v"].Value;
    }

    /// <summary>Holds a version line of a document to the projects: the line the pattern finds, each of its groups the project's version.</summary>
    private static void AssertLine(string document, string pattern, params (string Group, string Version)[] versions)
    {
        var match = Regex.Match(ProofMarkdown.Read(document), pattern, RegexOptions.Multiline);
        Assert.That(match.Success, Is.True, $"{document}: the line that names the version ({pattern})");
        if (!match.Success)
            return;

        foreach (var (group, version) in versions)
            Assert.That(match.Groups[group].Value, Is.EqualTo(version), $"{document}: '{match.Value}' names another version than the project's; move the line with the project");
    }

    #endregion
}
