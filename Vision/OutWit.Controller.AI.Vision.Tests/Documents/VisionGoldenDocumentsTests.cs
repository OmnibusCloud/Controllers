using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Documents;

/// <summary>
/// The golden documents: every document of six fixture runs (a clean run; a dispute resolved; a dispute
/// with no majority; refusals and a node's fault; structural failures; a Grid that does not bind), as
/// the writers write them from the runs' ledgers, held byte for byte to the files committed under
/// <c>Documents/Golden/</c>. With <see cref="WRITE_VARIABLE"/> set to 1 the test writes them instead,
/// after a change of the code that changes them. No document names a machine, a user, a folder, a
/// ticket, a blob or a time of a machine: every golden document is searched for each.
/// </summary>
[TestFixture]
public sealed partial class VisionGoldenDocumentsTests
{
    #region Constants

    /// <summary>The variable that has the test write the golden documents.</summary>
    public const string WRITE_VARIABLE = "WITAI_VISION_WRITE_GOLDEN";

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Runs()
    {
        return VisionGoldenRuns.NAMES.Select(name => new TestCaseData(name).SetName($"{{m}}({name})"));
    }

    #endregion

    #region Golden Tests

    [TestCaseSource(nameof(Runs))]
    public void EveryDocumentOfTheRunIsTheGoldenOneTest(string name)
    {
        var documents = VisionGoldenRuns.Documents(VisionGoldenRuns.Of(name));
        var folder = VisionTestPaths.Of($"{VisionTestPaths.GOLDEN}/{name}");

        if (Environment.GetEnvironmentVariable(WRITE_VARIABLE) == "1")
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
            Directory.CreateDirectory(folder);
            foreach (var (file, bytes) in documents)
                File.WriteAllBytes(Path.Combine(folder, file), bytes);
            Assert.Pass($"the golden documents of {name} were written");
        }

        Assert.Multiple(() =>
        {
            Assert.That(Directory.GetFiles(folder).Select(Path.GetFileName).Order(StringComparer.Ordinal), Is.EqualTo(documents.Keys), "the run's documents and nothing else");
            foreach (var (file, bytes) in documents)
            {
                var path = Path.Combine(folder, file);
                Assert.That(File.Exists(path) ? File.ReadAllBytes(path) : [], Is.EqualTo(bytes),
                    $"{name}/{file} is not what the writers write: run this test with {WRITE_VARIABLE}=1 to write it");
            }
        });
    }

    [TestCaseSource(nameof(Runs))]
    public void NoDocumentNamesAMachineAUserAFolderATicketOrATimeTest(string name)
    {
        var run = VisionGoldenRuns.Of(name);
        var forbidden = Forbidden(run);

        Assert.Multiple(() =>
        {
            foreach (var (file, bytes) in Golden(name))
            {
                // The masks' RLE is text of its own alphabet (digits, letters, ':', a backslash): it is no name and no time.
                var text = Counts().Replace(Encoding.UTF8.GetString(bytes), "\"counts\":\"\"");
                foreach (var value in forbidden)
                    Assert.That(text, Does.Not.Contain(value).IgnoreCase, $"{name}/{file} names '{value}'");

                Assert.That(Guid().IsMatch(text), Is.False, $"{name}/{file} holds an id: a blob, a ticket or a node");
                Assert.That(AbsolutePath().IsMatch(text), Is.False, $"{name}/{file} holds a path");
                Assert.That(TimeOfDay().IsMatch(text), Is.False, $"{name}/{file} holds a time");
                foreach (Match date in Date().Matches(text))
                {
                    Assert.That(file, Does.StartWith("shard-"), $"{name}/{file} holds a date");
                    Assert.That(text[..date.Index], Does.EndWith("\"date_created\":\""), $"{name}/{file}: a date that is not the day the dataset was assembled, from the server");
                }
            }
        });
    }

    [Test]
    public void TheGoldenRunsSayWhatTheyAreForTest()
    {
        var reports = VisionGoldenRuns.NAMES.ToDictionary(name => name, name => Json(name, "report.json"));
        var integrity = VisionGoldenRuns.NAMES.ToDictionary(name => name, name => Json(name, "integrity.json"));

        Assert.Multiple(() =>
        {
            Assert.That(Alarms(reports[VisionGoldenRuns.CLEAN]), Is.Empty, "a clean run alarms nobody");
            Assert.That(Alarms(reports[VisionGoldenRuns.DISPUTE_RESOLVED]), Is.EqualTo(new[] { VisionRunWords.ALARM_LIES }));
            Assert.That(Summary(integrity[VisionGoldenRuns.DISPUTE_RESOLVED], "lies"), Is.EqualTo(2), "the liar's two answers");
            Assert.That(Alarms(reports[VisionGoldenRuns.DISPUTE_NO_MAJORITY]), Is.EqualTo(new[] { VisionRunWords.ALARM_DISPUTED }));
            Assert.That(Summary(integrity[VisionGoldenRuns.DISPUTE_NO_MAJORITY], "disputed"), Is.EqualTo(1));
            Assert.That(Summary(integrity[VisionGoldenRuns.REFUSALS], "rejected_results"), Is.EqualTo(3));
            Assert.That(Summary(integrity[VisionGoldenRuns.REFUSALS], "repairs"), Is.EqualTo(2));
            Assert.That(Alarms(reports[VisionGoldenRuns.STRUCTURAL]), Is.EqualTo(new[] { VisionRunWords.ALARM_STRUCTURAL, VisionRunWords.ALARM_CATEGORY_ABSENT }));
            Assert.That(Alarms(reports[VisionGoldenRuns.UNBOUND]), Is.EqualTo(new[] { VisionRunWords.ALARM_NOT_BOUND }));
            Assert.That(integrity[VisionGoldenRuns.UNBOUND].GetProperty("summary").GetProperty("binding").GetString(), Is.EqualTo(VisionRunWords.UNBOUND));
        });
    }

    #endregion

    #region Tools

    /// <summary>The golden documents of a run, as committed.</summary>
    public static IEnumerable<(string File, byte[] Bytes)> Golden(string name)
    {
        var folder = VisionTestPaths.Of($"{VisionTestPaths.GOLDEN}/{name}");
        return Directory.GetFiles(folder).Order(StringComparer.Ordinal).Select(path => (Path.GetFileName(path), File.ReadAllBytes(path)));
    }

    /// <summary>
    /// What no document may hold: this machine's name and its user's, the temporary folder, the
    /// repository's folder, and the ids of the run's blobs.
    /// </summary>
    private static List<string> Forbidden(VisionGoldenRun run)
    {
        var values = new List<string?>
        {
            Environment.MachineName, Environment.UserName, Path.GetTempPath().TrimEnd('\\', '/'), VisionTestPaths.SolutionRoot(),
            VisionTestPaths.SolutionRoot().Replace('\\', '/')
        };
        foreach (var chunk in run.Ledger.Chunks)
        {
            values.Add(chunk.ImagesBlobId.ToString("D"));
            values.Add(chunk.AnnotationsBlobId.ToString("D"));
            values.Add(chunk.ImagesBlobId.ToString("N"));
        }

        return values.OfType<string>().Where(value => value.Length >= 3).Distinct().ToList();
    }

    private static JsonElement Json(string run, string file)
    {
        using var document = JsonDocument.Parse(Golden(run).Single(item => item.File == file).Bytes);
        return document.RootElement.Clone();
    }

    private static List<string> Alarms(JsonElement report)
    {
        return [.. report.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()!)];
    }

    private static long Summary(JsonElement integrity, string member)
    {
        return integrity.GetProperty("summary").GetProperty(member).GetInt64();
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex Guid();

    [GeneratedRegex(@"([A-Za-z]:[\\/])|(/home/)|(/Users/)|(/tmp/)|(/var/)")]
    private static partial Regex AbsolutePath();

    [GeneratedRegex(@"""counts"":""(\\.|[^""\\])*""")]
    private static partial Regex Counts();

    [GeneratedRegex(@"\b\d{1,2}:\d{2}(:\d{2})?\b")]
    private static partial Regex TimeOfDay();

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}")]
    private static partial Regex Date();

    #endregion
}
