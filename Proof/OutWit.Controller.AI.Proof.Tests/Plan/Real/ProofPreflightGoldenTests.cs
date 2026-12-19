using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Tests.Lang.Real;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan.Real;

/// <summary>
/// The preflight of the golden items as a lab would send them, whole in the log. The texts are not in the
/// repository: the job "texts" of the workflow fetches them.
/// </summary>
[TestFixture]
[Category(ProofLangGoldenTests.CATEGORY)]
public sealed class ProofPreflightGoldenTests
{
    #region Constants

    private static readonly JsonSerializerOptions WRITTEN = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    #endregion

    #region Tests

    [Test]
    public void ThePreflightOfTheGoldenItemsIsWhatARunWouldMakeOfThemTest()
    {
        var path = Path.Combine(Path.GetTempPath(), $"proof-golden-{Guid.NewGuid():N}.jsonl");
        File.WriteAllBytes(path, ProofItemSetGolden.Set());
        try
        {
            var watch = Stopwatch.StartNew();
            var preflight = ProofPreflightReport.Of(path, new ProofCheckOptionsData());
            TestContext.Out.WriteLine($"made in {watch.ElapsedMilliseconds} ms");
            TestContext.Out.WriteLine(JsonSerializer.Serialize(preflight, WRITTEN));

            Assert.Multiple(() =>
            {
                Assert.That((preflight.Runnable, preflight.Rows, preflight.Accepted, preflight.Refused), Is.EqualTo((true, 646, 636, 10)));
                Assert.That((preflight.Challenges, preflight.Packages, preflight.ItemsPerPackage), Is.EqualTo((512, 9, 71)));
                Assert.That(preflight.NominalCheckBoundSeconds, Is.EqualTo((636 + 2 * (50 + 50)) * 60), "the items, and twice the most the two samples check again");
            });
        }
        finally
        {
            File.Delete(path);
        }
    }

    #endregion
}
