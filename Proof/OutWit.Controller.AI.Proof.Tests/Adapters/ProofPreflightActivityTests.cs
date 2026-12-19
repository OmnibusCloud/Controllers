using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Data.References;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Adapters;

/// <summary>
/// <c>Proof.Preflight</c> through the engine's own entry of its adapter, with a job and variables of the
/// test's own: the report of the set the first argument names under the options of the second, the defaults
/// without options, a cancelled job, and calls that are none.
/// </summary>
[TestFixture]
public sealed class ProofPreflightActivityTests
{
    #region Constants

    private const string ITEMS = "items";
    private const string OPTIONS = "options";
    private const string RETURNED = "result";

    #endregion

    #region Fields

    private ProofTestProcessingManager m_jobs = null!;
    private ProofTestBlobService m_blobs = null!;
    private string m_folder = null!;
    private string m_path = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"proof-preflight-{Guid.NewGuid():N}");
        m_jobs = new ProofTestProcessingManager();
        m_blobs = new ProofTestBlobService(m_folder);
        m_path = Path.Combine(m_folder, "items.jsonl");
        File.WriteAllText(m_path, ProofItemSets.Line("a") + "\n{\n");
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    #endregion

    #region Tests

    [Test]
    public async Task TheReportOfTheSetAndTheOptionsIsReturnedTest()
    {
        var options = new ProofCheckOptionsData { HardCapSeconds = 30, Confirm = ProofConfirm.Sample, ConfirmRate = 0.5 };
        var variables = new ProofHostVariables().With(ITEMS, await m_blobs.UploadFileAsync(m_path)).With(OPTIONS, options);

        var status = await RunAsync(variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());
        var report = (ProofCheckPreflightData)variables.Of(RETURNED)!;
        Assert.That((report.Runnable, report.Accepted, report.Refused, report.NominalCheckBoundSeconds), Is.EqualTo((true, 1, 1, 3 * 30L)), "the item, and twice more as the sample checks it again");
        Assert.That(report.Is(ProofPreflightReport.Of(m_path, options)), Is.True);
    }

    [Test]
    public async Task WithoutOptionsTheDefaultsAreReportedTest()
    {
        var variables = new ProofHostVariables().With(ITEMS, await m_blobs.UploadFileAsync(m_path)).With(OPTIONS, null);

        var status = await RunAsync(variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());
        Assert.That(((ProofCheckPreflightData)variables.Of(RETURNED)!).Is(ProofPreflightReport.Of(m_path, null)), Is.True);
    }

    [Test]
    public async Task AJobWithoutASetFailsTest()
    {
        foreach (var variables in new[] { new ProofHostVariables(), new ProofHostVariables().With(ITEMS, Guid.Empty) })
        {
            var status = await RunAsync(variables);

            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(status.Message, Does.Contain("'Items'"));
            Assert.That(variables.Of(RETURNED), Is.Null);
        }
    }

    [Test]
    public async Task ACancelledJobReturnsNothingTest()
    {
        var variables = new ProofHostVariables().With(ITEMS, await m_blobs.UploadFileAsync(m_path));
        m_jobs.Cancel();

        var status = await RunAsync(variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Cancelled), status.ToString());
        Assert.That(variables.Of(RETURNED), Is.Null);
    }

    [Test]
    public void ACallThatIsNoneIsRefusedByNameTest()
    {
        Assert.That(() => ProofAdapterTools.References([(WitReference)ITEMS], NullLogger.Instance, "Items", "Options"), Throws.ArgumentException.With.Message.EqualTo("Expected 2 parameter(s), got 1."));
        Assert.That(ProofAdapterTools.References([(WitReference)ITEMS, (WitReference)OPTIONS], NullLogger.Instance, "Items", "Options").Select(reference => reference.ToString()), Is.EqualTo(new[] { ITEMS, OPTIONS }));
    }

    #endregion

    #region Tools

    private Task<IWitProcessingStatus> RunAsync(ProofHostVariables variables)
    {
        var activity = new WitActivityProofPreflight { Items = (WitReference)ITEMS, Options = (WitReference)OPTIONS };
        activity.SetReturnReference(RETURNED);

        IWitProcessingAdapter adapter = new WitActivityAdapterProofPreflight(m_jobs, m_blobs, NullLogger.Instance);
        return Task.Run(() => adapter.Process(Guid.NewGuid(), Guid.NewGuid(), activity, null, variables, reportProgress: false));
    }

    #endregion
}
