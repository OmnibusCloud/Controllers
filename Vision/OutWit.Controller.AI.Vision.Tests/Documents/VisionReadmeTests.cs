using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Coco;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.AI.Vision.Tests.Model;

namespace OutWit.Controller.AI.Vision.Tests.Documents;

/// <summary>
/// The examples of the Model's README are written by the code, never typed: the manifest by the
/// manifest writer, the options and the preflight as the job documents carry them, a row of
/// <c>render-annotations/1</c> as Render writes it, the dataset's index, samples, report, integrity and
/// provenance from the golden runs' ledgers, the capabilities, and a shard's COCO file. With
/// <see cref="WRITE_VARIABLE"/> set to 1 the test writes them into the README instead, after a change of
/// the code that changes them. Every example of a document is valid by its schema.
/// </summary>
[TestFixture]
public sealed class VisionReadmeTests
{
    #region Constants

    /// <summary>The variable that has the test write the examples into the README.</summary>
    public const string WRITE_VARIABLE = "WITAI_VISION_WRITE_EXAMPLES";

    private const string README = "Vision/OutWit.Controller.AI.Vision.Model/README.md";

    #endregion

    #region Example Tests

    [Test]
    public void TheExamplesOfTheReadmeAreWhatTheCodeWritesTest()
    {
        var readme = VisionTestPaths.ReadText(README);
        var written = Examples();

        if (Environment.GetEnvironmentVariable(WRITE_VARIABLE) == "1")
        {
            var text = written.Aggregate(readme, (current, example) => VisionMarkdown.Replace(current, example.Key, example.Value));
            File.WriteAllText(VisionTestPaths.Of(README), text, new UTF8Encoding(false));
            Assert.Pass($"the examples were written into {README}");
        }

        Assert.Multiple(() =>
        {
            Assert.That(VisionMarkdown.Markers(readme), Is.EquivalentTo(written.Keys), "every example of the README is one the code writes");
            foreach (var (name, example) in written)
                Assert.That(VisionMarkdown.Block(readme, name), Is.EqualTo(example), $"the example '{name}' of the README is not what the code writes: run this test with {WRITE_VARIABLE}=1 to write it");
        });
    }

    [Test]
    public void EveryExampleOfADocumentIsValidByItsSchemaTest()
    {
        var written = Examples();
        var schemas = new Dictionary<string, string>
        {
            ["manifest"] = "vision-manifest.schema.json",
            ["dataset"] = "vision-dataset.schema.json",
            ["report"] = "vision-report.schema.json",
            ["integrity"] = "vision-integrity.schema.json",
            ["provenance"] = "vision-provenance.schema.json",
            ["capabilities"] = "vision-capabilities.schema.json",
            ["coco"] = "vision-coco.schema.json"
        };

        Assert.Multiple(() =>
        {
            foreach (var (name, schema) in schemas)
            {
                using var document = JsonDocument.Parse(written[name]);
                Assert.That(VisionSchemaCheck.IsValid(VisionSchemaTests.Schema(schema), document.RootElement), Is.True, name);
            }

            foreach (var line in written["samples"].Split('\n'))
            {
                using var document = JsonDocument.Parse(line);
                Assert.That(VisionSchemaCheck.IsValid(VisionSchemaTests.Schema("vision-samples.schema.json"), document.RootElement), Is.True, line);
            }

            Assert.That(VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(written["row"])).Word, Is.Null, "the row is one the reader takes");
            Assert.That(VisionManifestReader.Read(Encoding.UTF8.GetBytes(written["manifest"])).Word, Is.Null, "the manifest is one the reader takes");
        });
    }

    #endregion

    #region Tools

    /// <summary>Every example of the README, by its marker's name, as the code writes it.</summary>
    private static Dictionary<string, string> Examples()
    {
        var clean = VisionGoldenRuns.Of(VisionGoldenRuns.CLEAN);
        var structural = VisionGoldenRuns.Of(VisionGoldenRuns.STRUCTURAL);
        var resolved = VisionGoldenRuns.Of(VisionGoldenRuns.DISPUTE_RESOLVED);
        var documents = VisionGoldenRuns.Documents(clean);
        var manifest = VisionGoldenFrames.Manifest();
        var preflight = VisionPreflightRules.Evaluate(VisionPreflightRulesTests.Inventory(inventory => inventory.Objects.Add(new() { Name = "Mug.003", Type = "MESH", PassIndex = 1 })),
            VisionManifestReader.Read(VisionManifestWriter.Write(manifest)), VisionPreflightRulesTests.Options());
        var samples = Encoding.UTF8.GetString(VisionGoldenRuns.Documents(structural)[VisionDocumentWords.SAMPLES_FILE]).Split('\n').Take(3);

        return new Dictionary<string, string>
        {
            ["manifest"] = Text(VisionManifestWriter.Write(manifest)),
            ["options"] = JobDocument(VisionPreflightRulesTests.Options()),
            ["preflight"] = JobDocument(preflight),
            ["row"] = VisionTestRows.Line(clean.Rows[0][0]),
            ["dataset"] = Text(documents[VisionDocumentWords.DATASET_FILE]),
            ["samples"] = string.Join("\n", samples),
            ["report"] = Text(documents[VisionDocumentWords.REPORT_FILE]),
            ["integrity"] = Text(VisionGoldenRuns.Documents(resolved)[VisionDocumentWords.INTEGRITY_FILE]),
            ["provenance"] = Text(documents[VisionDocumentWords.PROVENANCE_FILE]),
            ["capabilities"] = Text(VisionCapabilitiesWriter.Write(VisionGoldenRuns.CONTROLLER_VERSION)),
            ["coco"] = Text(VisionCocoWriter.Write(manifest, clean.Rows[0].Take(2).ToList(), VisionGoldenRuns.CONTROLLER_VERSION, VisionGoldenRuns.COMPLETED))
        };
    }

    private static string Text(byte[] json)
    {
        return VisionExamplePrinter.Document(Encoding.UTF8.GetString(json));
    }

    /// <summary>
    /// A job document's value as the platform's vocabulary carries it: members in camel case, null
    /// members left out.
    /// </summary>
    private static string JobDocument(object value)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };
        return VisionExamplePrinter.Document(JsonSerializer.Serialize(value, value.GetType(), options));
    }

    #endregion
}
