using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Certify;
using OutWit.Controller.AI.Proof.Tests.Documents;

namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// Every JSON example of the application page is the code's, never typed: the item set, the replay's
/// manifest and challenge, both preflights, the capabilities document and the four documents of the
/// check run are what the controller's and the model's code write, held to the page block by block;
/// the two request documents are read the way the server's door reads them and held to the scripts'
/// signatures and the options' rules; every input example is read by its reader and taken by its
/// schema, and every document example by its schema and the model's validator. A JSON block without a
/// marker, or with a marker no test holds, fails. With the variable <see cref="WRITE_VARIABLE"/> set to
/// anything the test writes the examples into the page instead, after a change of the code that changes
/// them.
/// </summary>
[TestFixture]
public sealed class ProofApplicationExamplesTests
{
    #region Constants

    /// <summary>The variable that has the test write the examples into the page.</summary>
    public const string WRITE_VARIABLE = "WITAI_PROOF_WRITE_EXAMPLES";

    private const string APPLICATION = "Proof/OutWit.Controller.AI.Proof/docs/application.md";
    private const string CAPABILITIES = "Proof/OutWit.Controller.AI.Proof/docs/capabilities.md";
    private const string SCRIPTS = "Proof/OutWit.Controller.AI.Proof/Scripts";
    private const string CONTRACT = "OutWit.Cloud.Documents.JobDocumentContractAttribute";

    /// <summary>The examples the code writes.</summary>
    private static readonly string[] WRITTEN = ["items", "manifest", "challenge", "preflight-check", "preflight-replay", "capabilities", "results", "report", "integrity", "provenance"];

    /// <summary>The examples a lab writes by hand, which the code reads.</summary>
    private static readonly string[] READ = ["request-check", "request-replay"];

    /// <summary>The server's door, restated: names in camel case read without regard to case, enums by their words.</summary>
    private static readonly JsonSerializerOptions DOOR = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    #endregion

    #region Example Tests

    [Test]
    public void TheExamplesOfThePageAreWhatTheCodeWritesTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var written = Written();

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(WRITE_VARIABLE)))
        {
            var text = WRITTEN.Aggregate(page, (current, name) => ProofMarkdown.Replace(current, name, written[name]));
            File.WriteAllText(ProofMarkdown.PathOf(APPLICATION), text, new UTF8Encoding(false));
            Assert.Pass($"the examples were written into {APPLICATION}");
        }

        Assert.Multiple(() =>
        {
            foreach (var name in WRITTEN)
                Assert.That(ProofMarkdown.Block(page, name), Is.EqualTo(written[name]), $"the example '{name}' of {APPLICATION} is not what the code writes: run this test with {WRITE_VARIABLE} set to write it");
        });
    }

    [Test]
    public void EveryJsonBlockOfThePagesIsAnExampleTest()
    {
        var application = ProofMarkdown.Fenced(ProofMarkdown.Read(APPLICATION), "json");
        var capabilities = ProofMarkdown.Fenced(ProofMarkdown.Read(CAPABILITIES), "json");

        Assert.Multiple(() =>
        {
            Assert.That(application, Has.None.Empty, "every JSON block of the application page has an example marker right above it");
            Assert.That(application, Is.EquivalentTo(WRITTEN.Concat(READ)), "every example of the page is held here, and each once");
            Assert.That(capabilities, Is.Empty, "the capabilities page has no example of its own: the application page's capabilities document is it");
        });
    }

    [Test]
    public void TheInputExamplesAreTakenByTheirReadersAndSchemasTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var items = ProofDocumentRun.InputSchema("proof-items.schema.json");
        var preflight = ProofExamplesTests.Preflight();
        var manifestProblems = new List<string>();
        var challengeProblems = new List<string>();
        var manifest = ProofReplayManifestReader.Read(Encoding.UTF8.GetBytes(ProofMarkdown.Block(page, "manifest")), manifestProblems);
        var challenge = ProofReplayChallengeReader.Read(Encoding.UTF8.GetBytes(ProofMarkdown.Block(page, "challenge")), challengeProblems);
        using var replay = JsonDocument.Parse(ProofMarkdown.Block(page, "preflight-replay"));

        Assert.Multiple(() =>
        {
            foreach (var line in ProofMarkdown.Block(page, "items").Split('\n'))
                Assert.That(items.IsValid(ProofDocumentRun.Parse(line)), Is.True, line);

            Assert.That((preflight.Rows, preflight.Accepted, preflight.Refused), Is.EqualTo((5, 4, 1)), "five items, one of which the language layer refuses");
            Assert.That(preflight.Refusals.Single().Code, Is.EqualTo("command_not_allowed"), "a command of a hash sign");
            Assert.That(preflight.Refusals.Single().Construct, Does.StartWith("#"));

            Assert.That(ProofDocumentRun.InputSchema("proof-replay-manifest.schema.json").IsValid(ProofDocumentRun.Parse(ProofMarkdown.Block(page, "manifest"))), Is.True, "the manifest");
            Assert.That(manifest, Is.Not.Null, string.Join(" | ", manifestProblems));
            Assert.That(manifestProblems, Is.Empty);
            Assert.That(manifest?.Form, Is.EqualTo(ProofRunWords.EXPORT), "a submission of the export form");

            Assert.That(ProofDocumentRun.InputSchema("proof-challenge.schema.json").IsValid(ProofDocumentRun.Parse(ProofMarkdown.Block(page, "challenge"))), Is.True, "the challenge");
            Assert.That(challenge, Is.Not.Null, string.Join(" | ", challengeProblems));
            Assert.That(challengeProblems, Is.Empty);

            Assert.That(replay.RootElement.GetProperty("value").GetProperty("runnable").GetBoolean(), Is.True, "the submission's preflight lets the replay run");
            Assert.That(replay.RootElement.GetProperty("value").GetProperty("profileState").GetString(), Is.EqualTo(ProofRunWords.PINNED), "on the check profile's revision");
        });
    }

    [Test]
    public void TheDocumentExamplesAreTakenByTheirSchemasAndHoldTogetherTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var rows = ProofMarkdown.Block(page, "results").Split('\n').Select(ProofDocumentRun.Parse).ToList();
        var report = ProofDocumentRun.Parse(ProofMarkdown.Block(page, "report"));
        var integrity = ProofDocumentRun.Parse(ProofMarkdown.Block(page, "integrity"));
        var provenance = ProofDocumentRun.Parse(ProofMarkdown.Block(page, "provenance"));
        var capabilities = ProofDocumentRun.Parse(ProofMarkdown.Block(page, "capabilities"));

        Assert.Multiple(() =>
        {
            foreach (var row in rows)
                Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.RESULTS).IsValid(row), Is.True, row.ToString());

            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.REPORT).IsValid(report), Is.True, "the report");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.INTEGRITY).IsValid(integrity), Is.True, "the integrity document");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.PROVENANCE).IsValid(provenance), Is.True, "the provenance");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.CAPABILITIES).IsValid(capabilities), Is.True, "the capabilities document");
            Assert.That(ProofDocumentsValidator.CheckRun(rows, report, integrity, provenance).Select(violation => violation.Detail), Is.Empty, "the check run's documents hold together");
            Assert.That(rows, Has.Count.EqualTo(ProofMarkdown.Block(page, "items").Split('\n').Length), "a row an item of the set");
        });
    }

    [Test]
    public void TheRefusedRowsOfTheResultsAreWhatTheReaderSaysTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var refusals = ProofExamplesTests.Preflight().Refusals;
        var refused = ProofMarkdown.Block(page, "results").Split('\n').Select(ProofDocumentRun.Parse)
            .Where(row => row.GetProperty("status").GetString() == ProofRunWords.REFUSED).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(refused, Has.Count.EqualTo(refusals.Count), "a refused row for every refusal of the preflight");
            foreach (var row in refused)
            {
                // The set has no blank line: a refusal's line of the set is the row's index and one.
                var refusal = refusals.Single(refusal => refusal.Row == row.GetProperty("index").GetInt32() + 1);
                Assert.That(row.GetProperty("code").GetString(), Is.EqualTo(refusal.Code), "the code");
                Assert.That(row.GetProperty("message").GetString(), Is.EqualTo(refusal.Reason), "a refused row's message is the reader's reason");
                Assert.That(row.GetProperty("field").GetString(), Is.EqualTo(refusal.Field), "the field");
                Assert.That(row.GetProperty("line").GetInt32(), Is.EqualTo(refusal.Line), "the line");
            }
        });
    }

    #endregion

    #region Request Tests

    [TestCase("request-check", typeof(ProofCheckOptionsData))]
    [TestCase("request-replay", typeof(ProofReplayOptionsData))]
    public void ARequestIsReadAsItsScriptTakesItTest(string name, Type optionsType)
    {
        using var request = JsonDocument.Parse(ProofMarkdown.Block(ProofMarkdown.Read(APPLICATION), name));
        var root = request.RootElement;
        var script = root.GetProperty("script").GetString()!;
        var signature = Signature(script);
        var parameters = root.GetProperty("parameters").EnumerateArray().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("schemaVersion").GetInt32(), Is.EqualTo(1));
            Assert.That(parameters, Has.Count.EqualTo(signature.Count), $"{script} takes {signature.Count} parameters");
            foreach (var (parameter, type) in parameters.Zip(signature))
            {
                if (type == "Blob")
                {
                    Assert.That(parameter.GetProperty("kind").GetString(), Is.EqualTo("uuid"), "a blob is its id");
                    Assert.That(Guid.TryParse(parameter.GetProperty("value").GetString(), out _), Is.True, "an id");
                    continue;
                }

                Assert.That(parameter.GetProperty("kind").GetString(), Is.EqualTo("document"), "the options are a document");
                Assert.That(type + "Data", Is.EqualTo(optionsType.Name), "the script takes the options of this page's type");
                Assert.That(parameter.GetProperty("type").GetString(), Is.EqualTo(ContractOf(optionsType)), "the document's type is the model's contract");

                var options = parameter.GetProperty("value").Deserialize(optionsType, DOOR)!;
                var problems = options is ProofCheckOptionsData check ? ProofCheckOptionsRules.Check(check) : ProofReplayOptionsRules.Check((ProofReplayOptionsData)options);
                Assert.That(problems, Is.Empty, "the options are in range");
                Assert.That(Described(options), Is.True, $"the options are what the page says: {options}");
            }
        });
    }

    [Test]
    public void TheSdkExampleCallsTheScriptAndReadsItsVariablesTest()
    {
        var sdk = ProofMarkdown.Block(ProofMarkdown.Read(APPLICATION), "sdk");
        var script = Regex.Match(sdk, "SubmitAsync\\(\"(?<s>[A-Za-z]+)\"").Groups["s"].Value;
        var text = ProofMarkdown.Read($"{SCRIPTS}/{script}.wit");
        var variables = Regex.Matches(sdk, "\\(\"(?<v>[a-z]+)\", \"[a-z-]+\\.[a-z]+\"\\)").Select(match => match.Groups["v"].Value).ToList();
        var members = Regex.Matches(sdk, "new ProofCheckOptionsData \\{(?<m>[^}]*)\\}").SelectMany(match => Regex.Matches(match.Groups["m"].Value, "(?<n>[A-Z][A-Za-z]+) =").Select(member => member.Groups["n"].Value)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(script, Is.EqualTo("ProofRun"));
            Assert.That(variables, Is.EquivalentTo(new[] { "results", "report", "integrity", "provenance" }), "the four documents");
            foreach (var variable in variables)
                Assert.That(text, Does.Contain($"Blob:{variable} = Proof.Collect(run, \"{variable}\");"), variable);

            Assert.That(sdk, Does.Contain($"WaitAsync<Guid?>(\"report\""), "the job is followed to a variable the script sets");
            Assert.That(members, Is.Not.Empty.And.SubsetOf(typeof(ProofCheckOptionsData).GetProperties().Select(property => property.Name)), "members of the options");
        });
    }

    #endregion

    #region Tools

    /// <summary>What the code writes of every example the page holds.</summary>
    private static Dictionary<string, string> Written()
    {
        var (manifest, challenge, project) = ProofReplayDrive.Submission();
        var check = ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(),
            ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["items"] = string.Join("\n", ProofDocumentSamples.ItemLines()),
            ["manifest"] = Page(Encoding.UTF8.GetString(manifest)),
            ["challenge"] = Page(Encoding.UTF8.GetString(challenge)),
            ["preflight-check"] = Page(ProofJobDocumentsTests.ValueDocument(ProofExamplesTests.Preflight())),
            ["preflight-replay"] = Page(ProofJobDocumentsTests.ValueDocument(ReplayPreflight(manifest, challenge, project))),
            ["capabilities"] = Page(ProofDocumentRun.Text(stream => ProofCapabilitiesWriter.Write(stream, ProofCapabilities.Of(null)))),
            ["results"] = string.Join("\n", check.Results),
            ["report"] = Page(check.Report),
            ["integrity"] = Page(check.Integrity),
            ["provenance"] = Page(check.Provenance)
        };
    }

    /// <summary>The host's preflight of a submission, as the script asks it.</summary>
    private static ProofReplayPreflightData ReplayPreflight(byte[] manifest, byte[] challenge, byte[] project)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"proof-page-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var files = new[] { ("manifest.json", manifest), ("challenge.json", challenge), ("project.bin", project) }.Select(file => Path.Combine(folder, file.Item1)).ToList();
            File.WriteAllBytes(files[0], manifest);
            File.WriteAllBytes(files[1], challenge);
            File.WriteAllBytes(files[2], project);
            return ProofReplayPreflight.Of(files[0], files[1], files[2], new ProofReplayOptionsData()).Data;
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>A JSON text as the page shows it.</summary>
    private static string Page(string json)
    {
        return ProofExamplePrinter.Document(json);
    }

    /// <summary>The types of a script's parameters, in their order, from its first line.</summary>
    private static List<string> Signature(string script)
    {
        var first = ProofMarkdown.Read($"{SCRIPTS}/{script}.wit").Split('\n')[0];
        var match = Regex.Match(first, $"^Job:{Regex.Escape(script)}\\((?<p>[^)]*)\\)");
        Assert.That(match.Success, Is.True, $"{script}.wit begins with its signature");
        return [.. match.Groups["p"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(parameter => parameter.Split(':')[0])];
    }

    /// <summary>The job document id a model type is published under.</summary>
    private static string ContractOf(Type type)
    {
        return type.GetCustomAttributesData().Where(attribute => attribute.AttributeType.FullName == CONTRACT).Select(attribute => (string)attribute.ConstructorArguments[0].Value!).Single();
    }

    /// <summary>Whether options read from the page's requests are the ones the page describes: two options of a check set, a replay of the full stage at the defaults.</summary>
    private static bool Described(object options)
    {
        return options switch
        {
            ProofCheckOptionsData check => check.Is(new ProofCheckOptionsData { MaxHeartbeats = 400_000, HardCapSeconds = 120 }),
            ProofReplayOptionsData replay => replay.Is(new ProofReplayOptionsData { Stages = ProofStages.Full }),
            _ => false
        };
    }

    #endregion
}
