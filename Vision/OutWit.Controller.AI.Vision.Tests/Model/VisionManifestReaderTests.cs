using System.Text;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Model;

/// <summary>
/// The manifest reader takes a <c>vision-manifest/1</c> as the writer writes it and as the specification
/// shows it, and refuses each rule a manifest breaks with its word: its size, its JSON, its keys, its
/// schema, its name, its categories (count, ids, names, supercategories), its instances (count,
/// <c>pass_index</c>, an unknown category), its parameters, its licence, its description.
/// </summary>
[TestFixture]
public sealed class VisionManifestReaderTests
{
    #region Constants

    private const string EXAMPLE = "{\"schema\": \"vision-manifest/1\", \"name\": \"objects-on-plane\"," +
                                   " \"categories\": [{\"id\": 1, \"name\": \"mug\", \"supercategory\": \"kitchen\"}, {\"id\": 2, \"name\": \"bowl\", \"supercategory\": \"kitchen\"}]," +
                                   " \"instances\": [{\"pass_index\": 1, \"category_id\": 1}, {\"pass_index\": 2, \"category_id\": 1}, {\"pass_index\": 3, \"category_id\": 2}]," +
                                   " \"parameters\": [{\"name\": \"camera_jitter\", \"range\": \"±0.2 m\"}], \"licence\": \"CC-BY-4.0\", \"description\": \"mugs and bowls\"}";

    #endregion

    #region Reading Tests

    [Test]
    public void TheSpecificationsExampleIsTakenTest()
    {
        var reading = Read(EXAMPLE);

        Assert.Multiple(() =>
        {
            Assert.That(reading.Word, Is.Null);
            Assert.That(reading.Manifest!.Name, Is.EqualTo("objects-on-plane"));
            Assert.That(reading.Manifest.Categories.Select(category => category.Name), Is.EqualTo(new[] { "mug", "bowl" }));
            Assert.That(reading.Manifest.CategoryOf(3), Is.EqualTo(2));
            Assert.That(reading.Manifest.CategoryOf(4), Is.Null);
            Assert.That(reading.Manifest.CategoryMap(), Is.EquivalentTo(reading.Manifest.Instances.ToDictionary(instance => instance.PassIndex, instance => instance.CategoryId)));
            Assert.That(reading.Manifest.Parameters.Single().Range, Is.EqualTo("±0.2 m"));
        });
    }

    [Test]
    public void AManifestTheWriterWritesReadsBackTest()
    {
        var manifest = VisionGoldenFrames.Manifest(plate: true);

        var reading = VisionManifestReader.Read(VisionManifestWriter.Write(manifest));

        Assert.That(reading.Manifest!.Is(manifest), Is.True);
    }

    [Test]
    public void TheOptionalMembersMayBeLeftOutTest()
    {
        var reading = Read("{\"schema\":\"vision-manifest/1\",\"name\":\"n\",\"categories\":[{\"id\":7,\"name\":\"a\"}],\"instances\":[{\"pass_index\":32767,\"category_id\":7}]}");

        Assert.Multiple(() =>
        {
            Assert.That(reading.Word, Is.Null);
            Assert.That(reading.Manifest!.Licence, Is.Empty);
            Assert.That(reading.Manifest.Categories[0].Supercategory, Is.Empty);
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void EachRuleAManifestBreaksHasItsWordTest()
    {
        var categories = string.Join(',', Enumerable.Range(1, 1001).Select(id => $"{{\"id\":{id},\"name\":\"c{id}\"}}"));

        Assert.Multiple(() =>
        {
            Assert.That(VisionManifestReader.Read(new byte[VisionManifestReader.MAX_BYTES + 1]).Word, Is.EqualTo(VisionManifestWords.TOO_LARGE));
            Assert.That(Read("{").Word, Is.EqualTo(VisionManifestWords.NOT_JSON));
            Assert.That(Read("[]").Word, Is.EqualTo(VisionManifestWords.NOT_JSON));
            Assert.That(Read(EXAMPLE.Replace("\"licence\"", "\"license\"", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.KEYS), "a key the format does not have");
            Assert.That(Read(EXAMPLE.Replace("\"name\": \"objects-on-plane\",", "", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.KEYS), "the name missing");
            Assert.That(Read(EXAMPLE.Replace("vision-manifest/1", "vision-manifest/2", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.SCHEMA));
            Assert.That(Read(EXAMPLE.Replace("objects-on-plane", new string('n', 65), StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.NAME));
            Assert.That(Read(EXAMPLE.Replace("{\"id\": 1, \"name\": \"mug\", \"supercategory\": \"kitchen\"}, {\"id\": 2, \"name\": \"bowl\", \"supercategory\": \"kitchen\"}", categories, StringComparison.Ordinal)).Word,
                Is.EqualTo(VisionManifestWords.CATEGORIES), "1,001 categories");
            Assert.That(Read(EXAMPLE.Replace("\"id\": 2", "\"id\": 1", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.CATEGORY_ID), "an id twice");
            Assert.That(Read(EXAMPLE.Replace("\"id\": 2", "\"id\": 65536", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.CATEGORY_ID));
            Assert.That(Read(EXAMPLE.Replace("\"bowl\"", "\"mug\"", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.CATEGORY_NAME), "a name twice");
            Assert.That(Read(EXAMPLE.Replace("\"name\": \"bowl\"", "\"name\": \"\"", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.CATEGORY_NAME));
            Assert.That(Read(EXAMPLE.Replace("\"instances\": [{\"pass_index\": 1, \"category_id\": 1}, {\"pass_index\": 2, \"category_id\": 1}, {\"pass_index\": 3, \"category_id\": 2}]", "\"instances\": []", StringComparison.Ordinal)).Word,
                Is.EqualTo(VisionManifestWords.INSTANCES));
            Assert.That(Read(EXAMPLE.Replace("\"pass_index\": 2", "\"pass_index\": 1", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.PASS_INDEX), "a pass_index twice");
            Assert.That(Read(EXAMPLE.Replace("\"pass_index\": 2", "\"pass_index\": 32768", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.PASS_INDEX));
            Assert.That(Read(EXAMPLE.Replace("\"pass_index\": 3, \"category_id\": 2", "\"pass_index\": 3, \"category_id\": 9", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.CATEGORY_UNKNOWN));
            Assert.That(Read(EXAMPLE.Replace("\"range\": \"±0.2 m\"", "\"range\": 0.2", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.PARAMETERS));
            Assert.That(Read(EXAMPLE.Replace("\"CC-BY-4.0\"", $"\"{new string('l', 4097)}\"", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.LICENCE));
            Assert.That(Read(EXAMPLE.Replace("\"mugs and bowls\"", "7", StringComparison.Ordinal)).Word, Is.EqualTo(VisionManifestWords.DESCRIPTION));
        });
    }

    #endregion

    #region Tools

    private static VisionManifestReading Read(string text)
    {
        return VisionManifestReader.Read(Encoding.UTF8.GetBytes(text));
    }

    #endregion
}
