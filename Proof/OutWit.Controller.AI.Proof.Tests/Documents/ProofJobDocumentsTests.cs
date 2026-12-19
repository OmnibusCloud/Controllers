using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OutWit.Common.Abstract;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The types the model package publishes into the platform's job document vocabulary, read and
/// written under the door's convention as the server reads and writes them (names in camel case,
/// read without regard to case; enums by their words; nulls left out): the options travel member
/// by member and a member left out is its default; a member the options do not have, or a value of
/// another type, is refused; the preflights and the diagnostics read back whole. The vocabulary the
/// package carries for a host without .NET names the same types, and a value goes from C# through
/// the Python binding and back unchanged, and from the C++ binding into C#, where the machine has
/// them (on the build server Python always, a C++ compiler off Windows).
/// </summary>
[TestFixture]
public sealed class ProofJobDocumentsTests
{
    #region Constants

    private const string CONTRACT = "OutWit.Cloud.Documents.JobDocumentContractAttribute";
    private const string DOCUMENTS = "Proof/OutWit.Controller.AI.Proof.Model/Documents";

    /// <summary>The door's convention for the value of a document, restated: the server's door is no package a test can reference.</summary>
    private static readonly JsonSerializerOptions DOOR = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>The verifications of a check run, none of which has a cap of its own.</summary>
    private static readonly string[] CHECK_VERIFICATIONS = [ProofResultWords.CHECK, ProofResultWords.CONFIRM, ProofResultWords.RECHECK];

    private static readonly IReadOnlyDictionary<string, Type> PUBLISHED = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        ["proof.checkOptions@1"] = typeof(ProofCheckOptionsData),
        ["proof.replayOptions@1"] = typeof(ProofReplayOptionsData),
        ["proof.checkPreflight@1"] = typeof(ProofCheckPreflightData),
        ["proof.replayPreflight@1"] = typeof(ProofReplayPreflightData),
        ["proof.diagnostics@1"] = typeof(ProofRuntimeDiagnosticsData),
        ["proof.count@1"] = typeof(ProofCountData),
        ["proof.refusal@1"] = typeof(ProofRefusalData),
        ["proof.cap@1"] = typeof(ProofCapData)
    };

    #endregion

    #region Vocabulary Tests

    [Test]
    public void TheModelPackagePublishesTheEightTypesOfTheContractTest()
    {
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), DOCUMENTS, "proof.schema.json")));
        var vocabulary = schema.RootElement.GetProperty("x-oc-vocabulary");

        Assert.Multiple(() =>
        {
            Assert.That(Published(), Is.EquivalentTo(PUBLISHED));
            Assert.That(vocabulary.GetProperty("types").EnumerateArray().Select(type => type.GetString()), Is.EquivalentTo(PUBLISHED.Keys));
            Assert.That(vocabulary.GetProperty("component").GetString(), Is.EqualTo("proof"));
            Assert.That(vocabulary.GetProperty("source").GetProperty("version").GetString(), Is.EqualTo(ProofTestPaths.ModelVersion()), "the vocabulary is the model's of this version");
        });
    }

    [Test]
    public void TheVocabularysEnumsAreTheDocumentsWordsTest()
    {
        using var schema = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), DOCUMENTS, "proof.schema.json")));
        var definitions = schema.RootElement.GetProperty("$defs");

        Assert.Multiple(() =>
        {
            Assert.That(Words(nameof(ProofConfirm)), Is.EqualTo(ProofRunWords.CONFIRM));
            Assert.That(Words(nameof(ProofStages)), Is.EqualTo(ProofRunWords.STAGES));
            Assert.That(Words(nameof(ProofForm)), Is.EqualTo(ProofRunWords.FORMS));
            Assert.That(Words(nameof(ProofProfileState)), Is.EqualTo(ProofRunWords.PROFILE_STATES));
            Assert.That(Words(nameof(ProofCapState)), Is.EquivalentTo(ProofRunWords.CAP_STATES));
            Assert.That(Words(nameof(ProofCapVerification)), Is.EqualTo(ProofResultWords.VERIFICATIONS.Except(CHECK_VERIFICATIONS)));
        });
        return;

        IEnumerable<string?> Words(string type) => definitions.GetProperty(type).GetProperty("enum").EnumerateArray().Select(word => word.GetString());
    }

    #endregion

    #region Options Tests

    [Test]
    public void EveryOptionTravelsInADocumentTest()
    {
        var check = Read<ProofCheckOptionsData>("""
            {"profile": "lean-4.36.0-mathlib-fc4f59e5", "maxHeartbeats": 400000, "hardCapSeconds": 90, "permittedAxioms": ["propext"],
             "allowNative": true, "confirm": "sample", "confirmRate": 0.25, "recheckRate": 0}
            """);
        var replay = Read<ProofReplayOptionsData>("""{"stages": "both", "permittedAxioms": [], "allowNative": false, "memoryCapMb": 8192, "wallCapMinutes": 120}""");

        Assert.Multiple(() =>
        {
            Assert.That(check.Is(CheckOptions()), Is.True, check.ToString());
            Assert.That(replay.Is(ReplayOptions()), Is.True, replay.ToString());
            Assert.That(ProofCheckOptionsRules.Check(check), Is.Empty);
            Assert.That(ProofReplayOptionsRules.Check(replay), Is.Empty);
        });
    }

    [Test]
    public void AMemberLeftOutIsItsDefaultTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Read<ProofCheckOptionsData>("{}").Is(new ProofCheckOptionsData()), Is.True, "the defaults, the axioms' and the shares' among them");
            Assert.That(Read<ProofReplayOptionsData>("{}").Is(new ProofReplayOptionsData()), Is.True);
            Assert.That(Read<ProofCheckOptionsData>("{\"PROFILE\": \"x\"}").Profile, Is.EqualTo("x"), "read without regard to case");
        });
    }

    [TestCase("max_heartbeats")]
    [TestCase("hard_cap_s")]
    [TestCase("hardCapSecond")]
    [TestCase("fuel")]
    public void AMemberTheCheckOptionsDoNotHaveIsRefusedTest(string member)
    {
        // Left unread, the member would leave its option at the default without a word: a run under
        // other options than its lab asked for.
        Assert.That(() => Read<ProofCheckOptionsData>($"{{\"{member}\": 30}}"), Throws.InstanceOf<JsonException>().With.Message.Contains(member));
    }

    [TestCase("memory_cap_mb")]
    [TestCase("wall_cap_min")]
    [TestCase("kernels")]
    public void AMemberTheReplayOptionsDoNotHaveIsRefusedTest(string member)
    {
        Assert.That(() => Read<ProofReplayOptionsData>($"{{\"{member}\": 30}}"), Throws.InstanceOf<JsonException>().With.Message.Contains(member));
    }

    [TestCase("\"maxHeartbeats\": \"30\"")]
    [TestCase("\"hardCapSeconds\": 1.5")]
    [TestCase("\"confirm\": \"every\"")]
    [TestCase("\"allowNative\": 1")]
    [TestCase("\"permittedAxioms\": \"propext\"")]
    public void AValueOfAnotherTypeIsRefusedTest(string member)
    {
        Assert.That(() => Read<ProofCheckOptionsData>($"{{{member}}}"), Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void AStageThatIsNoWordIsRefusedTest()
    {
        Assert.That(() => Read<ProofReplayOptionsData>("{\"stages\": \"half\"}"), Throws.InstanceOf<JsonException>());
    }

    #endregion

    #region Value Document Tests

    [TestCase("\"form\": \"export\"", true)]
    [TestCase("\"form\": \"exported\"", false)]
    [TestCase("\"stages\": \"fast\"", true)]
    [TestCase("\"stages\": \"\"", false)]
    [TestCase("\"profileState\": \"to_make\"", true)]
    [TestCase("\"profileState\": \"made\"", false)]
    [TestCase("\"caps\": [{\"verification\": \"export_compiled\", \"state\": \"resolved\"}]", true)]
    [TestCase("\"caps\": [{\"verification\": \"check\"}]", false)]
    [TestCase("\"caps\": [{\"state\": \"pending\"}]", false)]
    public void APreflightsWordIsOneOfItsTypeTest(string member, bool isWord)
    {
        Assert.That(() => Read<ProofReplayPreflightData>($"{{{member}}}"), isWord ? Throws.Nothing : Throws.InstanceOf<JsonException>());
    }

    [Test]
    public void ThePreflightsAndTheDiagnosticsReadBackWholeTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var value in Values())
            {
                var json = JsonSerializer.Serialize(value, value.GetType(), DOOR);
                var read = (ModelBase)JsonSerializer.Deserialize(json, value.GetType(), DOOR)!;
                Assert.That(read.Is(value), Is.True, $"{value.GetType().Name}: {json}");
            }
        });
    }

    [Test]
    public void AValueGoesThroughThePythonBindingAndBackUnchangedTest()
    {
        // The binding is written for Python 3.10 and later (keyword-only dataclasses).
        var python = ProofHostPrograms.Python();
        var version = python is null ? null : ProofHostPrograms.Run(python, ["-I", "-c", "import sys; print(sys.version_info >= (3, 10))"]).Output.Trim();
        if (version != "True")
        {
            var message = python is null
                ? "No Python is on this machine's path: the round trip through the Python binding needs one."
                : "The machine's Python is older than 3.10, the binding's least version.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        var values = Values();
        var documents = "[" + string.Join(",", values.Select(ValueDocument)) + "]";
        var script = Path.Combine(ProofTestPaths.TestsFolder(), "Documents", "proof_roundtrip.py");
        var (exit, output, error) = ProofHostPrograms.Run(python!, ["-I", "-B", script, Path.Combine(ProofTestPaths.SolutionRoot(), DOCUMENTS)], documents);

        Assert.That(exit, Is.Zero, error);
        using var returned = JsonDocument.Parse(output);
        var items = returned.RootElement.EnumerateArray().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(items, Has.Count.EqualTo(values.Count));
            foreach (var (item, value) in items.Zip(values))
            {
                var read = (ModelBase)item.GetProperty("value").Deserialize(PUBLISHED[item.GetProperty("type").GetString()!], DOOR)!;
                Assert.That(read.Is(value), Is.True, $"{value.GetType().Name}: {item.GetProperty("value").GetRawText()}");
            }
        });
    }

    [Test]
    public void AValueTheCppBindingWritesIsReadByTheDoorTest()
    {
        var compiler = ProofHostPrograms.Compiler();
        if (compiler is null)
        {
            const string MESSAGE = "No C++ compiler is on this machine's path: the C++ binding is compiled only where there is one.";
            if (ProofTestPaths.OnBuildServer && !OperatingSystem.IsWindows())
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        var folder = Path.Combine(Path.GetTempPath(), "proof-documents-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var source = Path.Combine(folder, "main.cpp");
            var program = Path.Combine(folder, OperatingSystem.IsWindows() ? "main.exe" : "main");
            File.WriteAllText(source, CPP, new UTF8Encoding(false));
            var (built, _, problems) = ProofHostPrograms.Run(compiler!, ["-std=c++17", "-I", Path.Combine(ProofTestPaths.SolutionRoot(), DOCUMENTS), source, "-o", program]);
            Assert.That(built, Is.Zero, problems);

            var (exit, output, error) = ProofHostPrograms.Run(program, []);
            Assert.That(exit, Is.Zero, error);
            var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            Assert.Multiple(() =>
            {
                Assert.That(lines, Has.Length.EqualTo(3));
                Assert.That(Read<ProofCheckOptionsData>(lines[0]).Is(CheckOptions()), Is.True, lines[0]);
                Assert.That(Read<ProofReplayOptionsData>(lines[1]).Is(ReplayOptions()), Is.True, lines[1]);
                Assert.That(Read<ProofCountData>(lines[2]).Is(new ProofCountData { Name = "command_not_allowed", Count = 3 }), Is.True, lines[2]);
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    #endregion

    #region Tools

    /// <summary>The C++ program: the options and a count built with the binding, one value document's value a line.</summary>
    private const string CPP = """
        #include <iostream>
        #include "proof_documents.hpp"

        int main() {
            using namespace omnibuscloud::documents::proof;
            proof_check_options check;
            check.profile = "lean-4.36.0-mathlib-fc4f59e5";
            check.max_heartbeats = 400000;
            check.hard_cap_seconds = 90;
            check.permitted_axioms = {"propext"};
            check.allow_native = true;
            check.confirm = proof_confirm::Sample;
            check.confirm_rate = 0.25;
            check.recheck_rate = 0.0;
            std::cout << check.to_json() << "\n";

            proof_replay_options replay;
            replay.stages = proof_stages::Both;
            replay.allow_native = false;
            replay.memory_cap_mb = 8192;
            replay.wall_cap_minutes = 120;
            std::cout << replay.to_json() << "\n";

            proof_count count;
            count.name = "command_not_allowed";
            count.count = 3;
            std::cout << count.to_json() << "\n";
            return 0;
        }
        """;

    private static T Read<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, DOOR)!;
    }

    /// <summary>A value of a published type as a document of the platform carries it.</summary>
    internal static string ValueDocument(ModelBase value)
    {
        var type = PUBLISHED.Single(published => published.Value == value.GetType()).Key;
        return $"{{\"schemaVersion\":1,\"kind\":\"document\",\"type\":\"{type}\",\"value\":{JsonSerializer.Serialize(value, value.GetType(), DOOR)}}}";
    }

    private static IReadOnlyDictionary<string, Type> Published()
    {
        var published = new Dictionary<string, Type>(StringComparer.Ordinal);
        foreach (var type in typeof(ProofCheckOptionsData).Assembly.GetTypes())
        {
            foreach (var attribute in type.GetCustomAttributesData().Where(attribute => attribute.AttributeType.FullName == CONTRACT))
            {
                if (attribute.ConstructorArguments is [{ Value: string id }])
                    published[id] = type;
            }
        }

        return published;
    }

    private static ProofCheckOptionsData CheckOptions()
    {
        return new ProofCheckOptionsData
        {
            Profile = "lean-4.36.0-mathlib-fc4f59e5", MaxHeartbeats = 400_000, HardCapSeconds = 90, PermittedAxioms = ["propext"], AllowNative = true, Confirm = ProofConfirm.Sample,
            ConfirmRate = 0.25, RecheckRate = 0
        };
    }

    private static ProofReplayOptionsData ReplayOptions()
    {
        return new ProofReplayOptionsData { Stages = ProofStages.Both, PermittedAxioms = [], AllowNative = false, MemoryCapMb = 8_192, WallCapMinutes = 120 };
    }

    /// <summary>A filled value of every published type a run returns or takes.</summary>
    private static List<ModelBase> Values()
    {
        var refusal = new ProofRefusalData { Row = 2, Id = "evil-eval", Field = "solution", Line = 1, Construct = "#eval", Code = "command_not_allowed", Reason = "#eval is not allowed in a solution" };
        return
        [
            CheckOptions(),
            ReplayOptions(),
            ProofExamplesTests.Preflight(),
            new ProofCheckPreflightData
            {
                Runnable = true, Rows = 5, Accepted = 4, Refused = 1, BytesRead = 598, BytesReadSha256 = ProofDocumentSamples.Digest("set"), Challenges = 4,
                RefusalCodes = [new ProofCountData { Name = "command_not_allowed", Count = 1 }], Refusals = [refusal], OptionProblems = [], Profile = "lean-4.36.0-mathlib-fc4f59e5",
                MaxHeartbeats = 200_000, HardCapSeconds = 60, PermittedAxioms = ["Classical.choice", "Quot.sound", "propext"], AllowNative = false, Confirm = ProofConfirm.All,
                ConfirmRate = 1, RecheckRate = 0.02, NominalCheckBoundSeconds = 240, Packages = 1, ItemsPerPackage = 4, Messages = ["A sentence."]
            },
            new ProofReplayPreflightData
            {
                Runnable = false, Form = ProofForm.Compiled, Stages = ProofStages.Both, ManifestProblems = ["'lean' must be 4.35.0 or later"], BlobBytes = 80_948_380, BlobSha256Matches = true,
                MetaLine = "lean4export 3.1.0", ChallengeRefusals = [refusal], OptionProblems = [], Theorems = ["Marton.pfr_conjecture"], PermittedAxioms = ["propext"],
                AllowNative = false, ProfileId = "lean-4.36.0-mathlib-fc4f59e5", ProfileState = ProofProfileState.Pinned,
                Caps =
                [
                    new ProofCapData { Verification = ProofCapVerification.Compare, State = ProofCapState.Resolved, MemoryBytes = 2L << 30, WallSeconds = 725, Machines = 3 },
                    new ProofCapData { Verification = ProofCapVerification.Kernel, State = ProofCapState.PendingArtifacts }
                ],
                Messages = ["A sentence."]
            },
            new ProofReplayPreflightData { ManifestProblems = ["the manifest is not a JSON object"], PermittedAxioms = ["propext"], Messages = ["A sentence."] },
            new ProofRuntimeDiagnosticsData
            {
                ControllerVersion = "1.0.0", Platform = "linux-x64", ToolchainsHeld = ["4.36.0"], ProfilesHeld = ["lean-4.36.0-mathlib-fc4f59e5"], FreeDiskBytes = 100L << 30,
                MemoryBytes = 32L << 30, AvailableMemoryBytes = 20L << 30, Sandbox = "bwrap", CheckDegree = 4, DegreeReason = "memory"
            }
        ];
    }

    #endregion
}
