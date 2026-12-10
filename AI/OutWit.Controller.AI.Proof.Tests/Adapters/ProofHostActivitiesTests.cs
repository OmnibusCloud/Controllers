using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Data.References;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Adapters;

/// <summary>
/// The host's activities beside the preflight, through the engine's own entry of their adapters, with a job,
/// services and variables of the test's own: the packages of a set, the capabilities document, the entries of
/// a preparation; a job that ends in words where there is nothing to return; and a folder that goes with the
/// call.
/// </summary>
[TestFixture]
public sealed class ProofHostActivitiesTests
{
    #region Constants

    private const string ITEMS = "items";
    private const string OPTIONS = "options";
    private const string PROFILE = "profile";
    private const string RETURNED = "result";

    #endregion

    #region Fields

    private ProofTestProcessingManager m_jobs = null!;
    private ProofTestTempStorage m_temp = null!;
    private ProofTestBlobService m_blobs = null!;
    private string m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"proof-host-{Guid.NewGuid():N}");
        m_jobs = new ProofTestProcessingManager();
        m_temp = new ProofTestTempStorage(Path.Combine(m_folder, "temp"));
        m_blobs = new ProofTestBlobService(Path.Combine(m_folder, "blobs"));
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    #endregion

    #region Split Tests

    [Test]
    public async Task ASplitReturnsItsPackagesTest()
    {
        var options = new ProofCheckOptionsData { HardCapSeconds = 30 };
        var variables = new ProofHostVariables().With(ITEMS, await SetAsync(130)).With(OPTIONS, options);

        var status = await SplitAsync(variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());
        var packages = (IReadOnlyList<ProofBatchData>)variables.Of(RETURNED)!;
        Assert.Multiple(() =>
        {
            Assert.That(packages.Select(package => package.EntryCount), Is.EqualTo(new[] { 65, 65 }));
            Assert.That(packages.Select(package => package.Options.HardCapSeconds), Has.All.EqualTo(30));
            Assert.That(m_blobs.Count, Is.EqualTo(3), "the set and the packages");
            Assert.That(m_temp.Left, Is.Empty);
            Assert.That(ProofJobSnapshot.Unkept(packages), Is.Null, "a server keeps the variable as it is");
        });
    }

    [Test]
    public async Task ASplitWithoutOptionsTakesTheDefaultsTest()
    {
        var variables = new ProofHostVariables().With(ITEMS, await SetAsync(1)).With(OPTIONS, null);

        Assert.That((await SplitAsync(variables)).Result, Is.EqualTo(WitProcessingResult.Completed));
        Assert.That(((IReadOnlyList<ProofBatchData>)variables.Of(RETURNED)!).Single().Options.Is(ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData())), Is.True);
    }

    [Test]
    public async Task ASplitThatCannotBeMadeSaysWhyTest()
    {
        var none = await SplitAsync(new ProofHostVariables());
        var empty = await SplitAsync(new ProofHostVariables().With(ITEMS, await SetAsync(0)));
        var options = await SplitAsync(new ProofHostVariables().With(ITEMS, await SetAsync(1)).With(OPTIONS, new ProofCheckOptionsData { HardCapSeconds = -1 }));

        Assert.Multiple(() =>
        {
            Assert.That(new[] { none, empty, options }.Select(status => status.Result), Has.All.EqualTo(WitProcessingResult.Failed));
            Assert.That(none.Message, Does.Contain("'Items'"));
            Assert.That(empty.Message, Does.Contain(ProofSplit.EMPTY));
            Assert.That(options.Message, Does.Contain("The run's options are refused"));
            Assert.That(m_temp.Left, Is.Empty);
        });
    }

    [Test]
    public async Task ACancelledSplitReturnsNothingAndLeavesNothingTest()
    {
        var variables = new ProofHostVariables().With(ITEMS, await SetAsync(300));
        m_blobs.BeforeUpload = _ =>
        {
            m_jobs.Cancel();
            return Task.CompletedTask;
        };

        var status = await SplitAsync(variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Cancelled), status.ToString());
        Assert.That(variables.Of(RETURNED), Is.Null);
        Assert.That(m_temp.Left, Is.Empty);
    }

    #endregion

    #region Capabilities Tests

    [Test]
    public async Task TheCapabilitiesAreADocumentInTheStoreTest()
    {
        var pool = new ProofPoolNodesFake().With<WitActivityProofConfirmBatch>(4);
        var variables = new ProofHostVariables();

        var status = await RunAsync(new WitActivityAdapterProofCapabilities(m_jobs, m_blobs, new ProofTestServices((typeof(IWitNodesManager), pool)), NullLogger.Instance), new WitActivityProofCapabilities(), variables);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());
        var text = await File.ReadAllTextAsync(m_blobs.PathOf((Guid)variables.Of(RETURNED)!));
        Assert.That(ProofDocumentRun.Parse(text).GetProperty("pool").GetProperty("nodes").GetInt32(), Is.EqualTo(4));
        Assert.That(pool.Ids.Where(id => text.Contains(id.ToString("N"), StringComparison.OrdinalIgnoreCase) || text.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase)), Is.Empty, "no machine is named");
    }

    #endregion

    #region Preparation Tests

    [Test]
    public async Task APreparationIsPlannedForEveryMachineTest()
    {
        var variables = new ProofHostVariables().With(PROFILE, "");

        var status = await PlanAsync(variables, new ProofTestServices((typeof(IWitNodesManager), new ProofPoolNodesFake().With<WitActivityProofPrepareProfile>(3))));

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());
        Assert.That(variables.Of(RETURNED), Is.EqualTo(Enumerable.Repeat(ProofProfilePins.ID, 3)));
        Assert.That(ProofJobSnapshot.Unkept(variables.Of(RETURNED)), Is.Null, "a server keeps the variable as it is");
    }

    [Test]
    public async Task WhereNothingIsPlannedTheJobEndsInWordsTest()
    {
        var none = await PlanAsync(new ProofHostVariables().With(PROFILE, ""), new ProofTestServices((typeof(IWitNodesManager), new ProofPoolNodesFake())));
        var unknown = await PlanAsync(new ProofHostVariables().With(PROFILE, ""), new ProofTestServices());
        var other = await PlanAsync(new ProofHostVariables().With(PROFILE, "another"), new ProofTestServices((typeof(IWitNodesManager), new ProofPoolNodesFake().With<WitActivityProofPrepareProfile>(3))));
        var unnamed = await PlanAsync(new ProofHostVariables(), new ProofTestServices());

        Assert.Multiple(() =>
        {
            Assert.That(new[] { none, unknown, other, unnamed }.Select(status => status.Result), Has.All.EqualTo(WitProcessingResult.Failed));
            Assert.That(none.Message, Does.Contain(ProofPlanPreparations.NO_MACHINE));
            Assert.That(unknown.Message, Does.Contain(ProofPlanPreparations.UNKNOWN));
            Assert.That(other.Message, Does.Contain(ProofPlanPreparations.OTHER_PROFILE));
            Assert.That(unnamed.Message, Does.Contain("'Profile'"));
        });
    }

    #endregion

    #region Tools

    private async Task<Guid> SetAsync(int rows)
    {
        var path = Path.Combine(m_folder, $"{Guid.NewGuid():N}.jsonl");
        await File.WriteAllTextAsync(path, string.Concat(Enumerable.Range(0, rows).Select(row => ProofItemSets.Line($"i{row}") + "\n")));
        return await m_blobs.UploadFileAsync(path);
    }

    private Task<IWitProcessingStatus> SplitAsync(ProofHostVariables variables)
    {
        var services = new ProofTestServices((typeof(IWitTempStorage), m_temp));
        return RunAsync(new WitActivityAdapterProofSplit(m_jobs, m_blobs, services, NullLogger.Instance), new WitActivityProofSplit { Items = (WitReference)ITEMS, Options = (WitReference)OPTIONS }, variables);
    }

    private Task<IWitProcessingStatus> PlanAsync(ProofHostVariables variables, IServiceProvider services)
    {
        return RunAsync(new WitActivityAdapterProofPlanPreparations(m_jobs, services, NullLogger.Instance), new WitActivityProofPlanPreparations { Profile = (WitReference)PROFILE }, variables);
    }

    private static Task<IWitProcessingStatus> RunAsync(IWitProcessingAdapter adapter, IWitActivity activity, ProofHostVariables variables)
    {
        ((OutWit.Engine.Data.Activities.WitActivityFunction)activity).SetReturnReference(RETURNED);
        return Task.Run(() => adapter.Process(Guid.NewGuid(), Guid.NewGuid(), activity, null, variables, reportProgress: false));
    }

    #endregion
}
