using System.Collections;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The scripts the controller comes with, read from their files and run through the engine's own loader with
/// Grid's fan-out and in-process machines, the toolchain's programs stood in for: the preflight that asks no
/// machine, the preparation that reaches every machine once, the diagnostics and the capabilities document;
/// and a set that the host splits and the machines check. Nothing that comes back names a machine.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofScriptTests
{
    #region Constants

    private const string PREFLIGHT = "ProofPreflight";
    private const string PREPARE = "ProofPrepareProfile";
    private const string DIAGNOSTICS = "ProofRuntimeDiagnostics";

    /// <summary>The way of a set to the machines: the host's packages, and a check of each.</summary>
    private const string CHECK = """
        Job:ProofCheckSet(Blob:items, ProofCheckOptions:opts)
        {
            ProofBatchCollection:packages = Proof.Split(items, opts);
            ProofResultBatchCollection:results = Grid.ForEach(package in packages) => Proof.CheckBatch(package);
        }
        """;

    #endregion

    #region Fields

    private ProofNodeRig m_node = null!;
    private ProofEngineRig m_engine = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_node = new ProofNodeRig();
        ProofNode.Give(m_node.Settings);
    }

    [TearDown]
    public void TearDown()
    {
        m_engine?.Dispose();
        m_node.Dispose();
    }

    #endregion

    #region Preflight Tests

    [Test]
    public async Task APreflightSaysWhatARunComesToAndAsksNoMachineTest()
    {
        Start(2);
        var path = Set(200);
        var options = new ProofCheckOptionsData { HardCapSeconds = 30 };

        var (status, variables) = await m_engine.ScriptAsync(PREFLIGHT, await m_engine.Blobs.UploadFileAsync(path), options);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        var report = (ProofCheckPreflightData)variables["result"].Value!;
        Assert.Multiple(() =>
        {
            Assert.That(report.Is(ProofPreflightReport.Of(path, options)), Is.True);
            Assert.That((report.Runnable, report.Accepted), Is.EqualTo((true, 200)));
            Assert.That(m_engine.Nodes.Given, Is.Empty);
        });
    }

    #endregion

    #region Preparation Tests

    [TestCase(1)]
    [TestCase(5)]
    public async Task APreparationReachesEveryMachineOnceTest(int machines)
    {
        Start(machines);

        var (status, variables) = await m_engine.ScriptAsync(PREPARE, "");

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        var prepared = ((IEnumerable)variables["result"].Value!).OfType<ProofPreparationData>().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(prepared, Has.Count.EqualTo(machines));
            Assert.That(variables["machines"].Value, Is.TypeOf<List<string>>().And.Count.EqualTo(machines), "the entries are kept by a server as a list");
            Assert.That(prepared.Select(entry => (entry.Prepared, entry.FaultCode)), Has.All.EqualTo((ProofPreparationData.PROFILE, "")));
            Assert.That(m_engine.Nodes.Given, Is.EquivalentTo(m_engine.Nodes.CompatibleNodes.Select(node => node.NodeId)), "one for each machine, as machines that are not measured are given their shares");
        });
        m_engine.AssertNoLeak(prepared.Select(entry => entry + entry.DegreeReason + entry.FaultMessage));
        AssertNamesNone(prepared.Select(entry => entry + entry.DegreeReason + entry.FaultMessage));
    }

    [TestCase(0, "", ProofPlanPreparations.NO_MACHINE)]
    [TestCase(2, "another", ProofPlanPreparations.OTHER_PROFILE)]
    public async Task APreparationOfNothingEndsInWordsTest(int machines, string profile, string words)
    {
        Start(machines);

        var (status, _) = await m_engine.ScriptAsync(PREPARE, profile);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
        Assert.That(status.Message, Does.Contain(words));
        Assert.That(m_engine.Nodes.Given, Is.Empty);
    }

    #endregion

    #region Diagnostics Tests

    [Test]
    public async Task TheDiagnosticsAndTheCapabilitiesAreOfTheSameBuildTest()
    {
        Start(3);

        var (status, variables) = await m_engine.ScriptAsync(DIAGNOSTICS);

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        var diagnostics = (ProofRuntimeDiagnosticsData)variables["result"].Value!;
        var text = await File.ReadAllTextAsync(m_engine.Blobs.PathOf((Guid)variables["capabilities"].Value!));
        var document = ProofDocumentRun.Parse(text);
        Assert.Multiple(() =>
        {
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.CAPABILITIES).IsValid(document), Is.True, text);
            Assert.That(diagnostics.ControllerVersion, Is.EqualTo(ControllerBuildInfo.VERSION).And.EqualTo(document.GetProperty("controller").GetString()));
            Assert.That(document.GetProperty("pool").GetProperty("nodes").GetInt32(), Is.EqualTo(3));
            Assert.That(document.GetProperty("pool").GetProperty("with_profile").GetProperty(ProofProfilePins.ID).GetInt32(), Is.Zero, "none of them is measured");
            Assert.That(m_engine.Nodes.Given, Is.Empty);
        });
        m_engine.AssertNoLeak([text]);
        AssertNamesNone([text]);
    }

    #endregion

    #region Set Tests

    [Test]
    public async Task APackageTheHostMadeIsCheckedByTheMachinesTest()
    {
        Start(2);
        var job = m_engine.Engine.Compile(CHECK);
        var blob = await m_engine.Blobs.UploadFileAsync(Set(130));

        var status = await m_engine.Engine.ScheduleAndWaitAsync(job, blob, new ProofCheckOptionsData());

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        m_engine.AssertKept(job.Variables);
        var packages = ((IEnumerable)job.Variables["packages"].Value!).OfType<ProofBatchData>().ToList();
        var answers = ((IEnumerable)job.Variables["results"].Value!).OfType<ProofResultBatchData>().ToDictionary(answer => answer.Ticket);
        Assert.Multiple(() =>
        {
            Assert.That(packages, Has.Count.EqualTo(2));
            foreach (var package in packages)
            {
                var rows = ProofNodeRig.Rows<ProofCheckRowData>(m_engine.Blobs, answers[package.Ticket], ProofPackageKind.Rows);
                Assert.That(rows.Select(row => row.Row.Verdict), Is.EqualTo(Enumerable.Repeat(ProofResultWords.ACCEPTED, 65)));
            }

            Assert.That(m_engine.Temp.Left, Is.Empty, "neither the host nor a machine leaves anything");
        });
        m_engine.AssertNoLeak(packages.Select(package => package.ToString()));
    }

    #endregion

    #region Tools

    private void Start(int machines)
    {
        m_engine = new ProofEngineRig(m_node.Root, machines);
    }

    private string Set(int rows)
    {
        var path = m_node.In($"items-{Guid.NewGuid():N}.jsonl");
        File.WriteAllLines(path, ProofNodeRig.Items(rows).Select(item => ProofItemSets.Line(item.Id, "", item.Challenge, item.Solution)));
        return path;
    }

    /// <summary>No text holds a machine's id.</summary>
    private void AssertNamesNone(IEnumerable<string?> texts)
    {
        var all = string.Join('\n', texts);
        foreach (var id in m_engine.Nodes.CompatibleNodes.Select(node => node.NodeId))
            Assert.That(all, Does.Not.Contain(id.ToString()).IgnoreCase.And.Not.Contain(id.ToString("N")).IgnoreCase);
    }

    #endregion
}
