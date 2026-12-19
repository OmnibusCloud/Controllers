using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Documents;

/// <summary>
/// The schemas under the Model's <c>docs/</c> are closed (no member beside the listed ones, every
/// member required but the manifest's optional ones), every list of words in them is the model's list
/// in its order, and every document the code writes is valid by its schema: every golden document of
/// every run, the capabilities, a manifest. A document with a member more, or a word that is not its
/// list's, is not.
/// </summary>
[TestFixture]
public sealed class VisionSchemaTests
{
    #region Constants

    private const string DOCS = "Vision/OutWit.Controller.AI.Vision.Model/docs";

    /// <summary>Every schema, by its file.</summary>
    public static readonly IReadOnlyList<string> FILES =
    [
        "vision-manifest.schema.json", "vision-dataset.schema.json", "vision-samples.schema.json", "vision-report.schema.json", "vision-integrity.schema.json",
        "vision-provenance.schema.json", "vision-capabilities.schema.json", "vision-coco.schema.json"
    ];

    /// <summary>Each member's list of words, by its schema and its path, and the model's list it is.</summary>
    private static readonly (string File, string Path, IReadOnlyList<string?> Words)[] LISTS =
    [
        ("vision-dataset.schema.json", "properties.excluded.required", [.. VisionDocuments.EXCLUDED]),
        ("vision-dataset.schema.json", "properties.assurance.required", [.. VisionRunWords.ASSURANCES]),
        ("vision-samples.schema.json", "properties.status.enum", [.. VisionRunWords.STATUSES]),
        ("vision-samples.schema.json", "properties.structural.enum", [.. VisionRunWords.STRUCTURAL_WORDS, null]),
        ("vision-samples.schema.json", "properties.assurance.enum", [.. VisionRunWords.ASSURANCES, null]),
        ("vision-report.schema.json", "properties.frames.properties.by_status.required", [.. VisionRunWords.STATUSES]),
        ("vision-report.schema.json", "properties.frames.properties.by_assurance.required", [.. VisionRunWords.ASSURANCES]),
        ("vision-report.schema.json", "properties.structural_by_word.required", [.. VisionRunWords.STRUCTURAL_WORDS]),
        ("vision-report.schema.json", "properties.sampling.properties.state.enum", [.. VisionRunWords.SAMPLINGS]),
        ("vision-report.schema.json", "properties.alarms.items.enum", [.. VisionRunWords.ALARMS]),
        ("vision-integrity.schema.json", "properties.summary.properties.dispute_causes.required", [.. VisionRunWords.DISPUTE_CAUSES]),
        ("vision-integrity.schema.json", "properties.summary.properties.dispute_outcomes.required", [.. VisionRunWords.DISPUTE_OUTCOMES]),
        ("vision-integrity.schema.json", "properties.summary.properties.structural_by_word.required", [.. VisionRunWords.STRUCTURAL_WORDS]),
        ("vision-integrity.schema.json", "properties.summary.properties.repairs_by_reason.required", [.. VisionRunWords.REPAIR_REASONS]),
        ("vision-integrity.schema.json", "properties.summary.properties.rejected.required", [.. VisionRunWords.REJECTED]),
        ("vision-integrity.schema.json", "properties.summary.properties.node_faults_by_code.required", [.. RenderAnnotatedFault.All]),
        ("vision-integrity.schema.json", "properties.summary.properties.sampling.enum", [.. VisionRunWords.SAMPLINGS]),
        ("vision-integrity.schema.json", "properties.summary.properties.binding.enum", [.. VisionRunWords.BINDINGS]),
        ("vision-integrity.schema.json", "properties.fan_outs.items.properties.round.enum", [.. VisionRunWords.ROUNDS]),
        ("vision-integrity.schema.json", "properties.fan_outs.items.properties.reason.enum", [.. VisionRunWords.RECHECK_REASONS, null]),
        ("vision-integrity.schema.json", "properties.disputes.items.properties.cause.enum", [.. VisionRunWords.DISPUTE_CAUSES]),
        ("vision-integrity.schema.json", "properties.disputes.items.properties.outcome.enum", [.. VisionRunWords.DISPUTE_OUTCOMES]),
        ("vision-provenance.schema.json", "properties.schemas.items.enum", [.. VisionDocumentWords.SCHEMAS]),
        ("vision-provenance.schema.json", "properties.render_options.properties.engine.enum", [.. Enum.GetNames<RenderEngine>()]),
        ("vision-provenance.schema.json", "properties.render_options.properties.format.enum", [.. Enum.GetNames<RenderFormat>()]),
        ("vision-provenance.schema.json", "properties.render_options.properties.colorDepth.enum", [.. Enum.GetNames<RenderColorDepth>()]),
        ("vision-capabilities.schema.json", "properties.engines.items.enum", [.. VisionDocumentWords.ENGINES]),
        ("vision-capabilities.schema.json", "properties.schemas.items.enum", [.. VisionDocumentWords.SCHEMAS])
    ];

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Files()
    {
        return FILES.Select(file => new TestCaseData(file).SetName($"{{m}}({file})"));
    }

    #endregion

    #region Schema Tests

    [TestCaseSource(nameof(Files))]
    public void EverySchemaIsClosedTest(string file)
    {
        var schema = Schema(file);
        var open = new List<string>();
        Walk(schema, "", (path, node) =>
        {
            if (!node.TryGetProperty("properties", out var properties) || path.Contains(".if", StringComparison.Ordinal) || path.Contains(".then", StringComparison.Ordinal))
                return;

            if (!node.TryGetProperty("additionalProperties", out var additional) || additional.ValueKind != JsonValueKind.False)
                open.Add($"{path}: additionalProperties");

            var required = node.TryGetProperty("required", out var listed) ? listed.EnumerateArray().Select(name => name.GetString()!).ToHashSet() : [];
            var optional = file == "vision-manifest.schema.json" ? new HashSet<string> { "parameters", "licence", "description", "supercategory" } : [];
            foreach (var property in properties.EnumerateObject().Where(property => !required.Contains(property.Name) && !optional.Contains(property.Name)))
                open.Add($"{path}.{property.Name}: not required");
        });

        Assert.Multiple(() =>
        {
            Assert.That(open, Is.Empty);
            Assert.That(VisionSchemaCheck.Keywords(schema).Distinct(), Is.Not.Empty, "the check reads every keyword the schema uses");
        });
    }

    [Test]
    public void EachListOfASchemaIsTheModelsListInItsOrderTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var (file, path, words) in LISTS)
            {
                var listed = At(Schema(file), path).EnumerateArray().Select(word => word.ValueKind == JsonValueKind.Null ? null : word.GetString()).ToList();
                Assert.That(listed, Is.EqualTo(words), $"{file}: {path}");
            }

            var lists = VisionCapabilitiesWriter.Lists();
            var capabilities = At(Schema("vision-capabilities.schema.json"), "properties.words.properties");
            Assert.That(capabilities.EnumerateObject().Select(member => member.Name), Is.EqualTo(lists.Select(list => list.Name)));
            foreach (var (name, words) in lists)
                Assert.That(capabilities.GetProperty(name).GetProperty("items").GetProperty("enum").EnumerateArray().Select(word => word.GetString()), Is.EqualTo(words), $"words.{name}");
        });
    }

    #endregion

    #region Document Tests

    [Test]
    public void EveryGoldenDocumentIsValidByItsSchemaTest()
    {
        var documents = 0;
        Assert.Multiple(() =>
        {
            foreach (var run in VisionGoldenRuns.NAMES)
            {
                foreach (var (file, bytes) in VisionGoldenDocumentsTests.Golden(run))
                {
                    foreach (var (schema, value) in Values(file, bytes))
                    {
                        documents++;
                        Assert.That(VisionSchemaCheck.IsValid(Schema(schema), value), Is.True, $"{run}/{file} by {schema}");
                    }
                }
            }
        });

        Assert.That(documents, Is.GreaterThan(400), "every line of every samples file too");
    }

    [Test]
    public void TheCapabilitiesAndAManifestAreValidByTheirSchemasTest()
    {
        var written = VisionCapabilitiesWriter.Write("1.0.0");
        if (VisionTestPaths.PythonOut("documents") is { } folder)
            File.WriteAllBytes(Path.Combine(folder, "capabilities.json"), written);

        using var capabilities = JsonDocument.Parse(written);
        using var manifest = JsonDocument.Parse(VisionManifestWriter.Write(VisionGoldenFrames.Manifest(plate: true)));

        Assert.Multiple(() =>
        {
            Assert.That(VisionSchemaCheck.IsValid(Schema("vision-capabilities.schema.json"), capabilities.RootElement), Is.True);
            Assert.That(VisionSchemaCheck.IsValid(Schema("vision-manifest.schema.json"), manifest.RootElement), Is.True);
        });
    }

    [Test]
    public void AMemberMoreOrAWordThatIsNotItsListsIsInvalidTest()
    {
        var report = Encoding.UTF8.GetString(VisionGoldenDocumentsTests.Golden(VisionGoldenRuns.CLEAN).Single(item => item.File == "report.json").Bytes);
        var sample = Encoding.UTF8.GetString(VisionGoldenDocumentsTests.Golden(VisionGoldenRuns.CLEAN).Single(item => item.File == "samples.jsonl").Bytes).Split('\n')[0];

        Assert.Multiple(() =>
        {
            Assert.That(Valid("vision-report.schema.json", report), Is.True);
            Assert.That(Valid("vision-report.schema.json", report.Replace("{\"schema\"", "{\"host\":\"a\",\"schema\"", StringComparison.Ordinal)), Is.False, "a member more");
            Assert.That(Valid("vision-report.schema.json", report.Replace("\"state\":\"as_asked\"", "\"state\":\"most\"", StringComparison.Ordinal)), Is.False, "a word more");
            Assert.That(Valid("vision-samples.schema.json", sample), Is.True);
            Assert.That(Valid("vision-samples.schema.json", sample.Replace("\"shard\":\"shard-00000\"", "\"shard\":null", StringComparison.Ordinal)), Is.False, "an ok frame names its shard");
        });
    }

    #endregion

    #region Tools

    /// <summary>The values of a golden file and the schema each is held to.</summary>
    private static IEnumerable<(string Schema, JsonElement Value)> Values(string file, byte[] bytes)
    {
        var schema = file switch
        {
            VisionDocumentWords.DATASET_FILE => "vision-dataset.schema.json",
            VisionDocumentWords.SAMPLES_FILE => "vision-samples.schema.json",
            VisionDocumentWords.REPORT_FILE => "vision-report.schema.json",
            VisionDocumentWords.INTEGRITY_FILE => "vision-integrity.schema.json",
            VisionDocumentWords.PROVENANCE_FILE => "vision-provenance.schema.json",
            _ when file.StartsWith("shard-", StringComparison.Ordinal) => "vision-coco.schema.json",
            _ => throw new InvalidOperationException($"no schema for {file}")
        };

        var lines = file == VisionDocumentWords.SAMPLES_FILE
            ? Encoding.UTF8.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            : [Encoding.UTF8.GetString(bytes)];
        foreach (var line in lines)
        {
            using var document = JsonDocument.Parse(line);
            yield return (schema, document.RootElement.Clone());
        }
    }

    private static bool Valid(string schema, string json)
    {
        using var document = JsonDocument.Parse(json);
        return VisionSchemaCheck.IsValid(Schema(schema), document.RootElement);
    }

    /// <summary>A schema of the Model's <c>docs/</c>.</summary>
    public static JsonElement Schema(string file)
    {
        using var document = JsonDocument.Parse(VisionTestPaths.Read($"{DOCS}/{file}"));
        return document.RootElement.Clone();
    }

    private static JsonElement At(JsonElement element, string path)
    {
        foreach (var part in path.Split('.'))
            element = element.GetProperty(part);
        return element;
    }

    private static void Walk(JsonElement node, string path, Action<string, JsonElement> visit)
    {
        if (node.ValueKind != JsonValueKind.Object)
            return;

        visit(path, node);
        foreach (var member in node.EnumerateObject())
        {
            switch (member.Name)
            {
                case "properties":
                    foreach (var property in member.Value.EnumerateObject())
                        Walk(property.Value, $"{path}.{property.Name}", visit);
                    break;
                case "items" or "if" or "then":
                    Walk(member.Value, $"{path}.{member.Name}", visit);
                    break;
                case "allOf":
                    var index = 0;
                    foreach (var part in member.Value.EnumerateArray())
                        Walk(part, $"{path}.allOf[{index++}]", visit);
                    break;
            }
        }
    }

    #endregion
}
