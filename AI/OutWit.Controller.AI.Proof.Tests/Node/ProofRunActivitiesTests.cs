using System.Collections;
using System.Text;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The host's activities of a run as a script calls them, through the engine's own loader and the real Grid: a
/// fan-out's word is a text, one variable is written again by every call, the platform says which package each
/// result came back for, and a call that is another one ends the job in words.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunActivitiesTests
{
    #region Constants

    private const string HEAD = "Job:ProofPart(Blob:items, ProofCheckOptions:opts) { Blob:run = Proof.Begin(items, opts); ProofBatchCollection:packages = Proof.Split(items, opts); "
                                + "ProofResultBatchCollection:returned = Grid.ForEach(package in packages) => Proof.CheckBatch(package); ";

    #endregion

    #region Fields

    private ProofNodeRig m_node = null!;

    private ProofEngineRig m_engine = null!;

    private Guid m_items;

    #endregion

    #region SetUp

    [SetUp]
    public async Task SetUp()
    {
        m_node = new ProofNodeRig();
        ProofNode.Give(m_node.Settings);
        m_engine = new ProofEngineRig(m_node.Root);
        m_items = await m_engine.Blobs.UploadBytesAsync(Encoding.UTF8.GetBytes(string.Join("\n", ProofNodeRig.Items(130).Select(item => ProofItemSets.Line(item.Id, "", item.Challenge, item.Solution)))), "items.jsonl");
    }

    [TearDown]
    public void TearDown()
    {
        m_engine.Dispose();
        m_node.Dispose();
    }

    #endregion

    #region Script Tests

    [Test]
    public async Task AFanOutIsTakenInAndItsResultsAreForgottenTest()
    {
        var (status, variables) = await RunAsync("run = Proof.Take(run, \"items\", packages, returned); returned = Proof.Forget(returned); }");
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);

        var ledger = await ProofLedger.OpenAsync((Guid)variables["run"].Value!, m_engine.Blobs);
        var section = ledger.Data.Sections.Single();
        Assert.Multiple(() =>
        {
            Assert.That((section.Word, section.Packages, section.Entries, section.Results, section.Bound, section.Answered), Is.EqualTo(("items", 2, 130, 2, 2, 130)), "the platform bound every result, though each was asked for once");
            Assert.That((IEnumerable)variables["returned"].Value!, Is.Empty);
            Assert.That(ledger.Data.Options.Is(ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData())), Is.True);
        });
        m_engine.AssertNoLeak([]);
    }

    [Test]
    public async Task AFanOutsWordCanBeAVariableTest()
    {
        var (status, variables) = await RunAsync("String:word = \"items\"; run = Proof.Take(run, word, packages, returned); }");

        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        Assert.That((await ProofLedger.OpenAsync((Guid)variables["run"].Value!, m_engine.Blobs)).Data.Sections, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task TheNextFanOutIsPlannedIntoTheSameVariablesTest()
    {
        // Nothing is to repair: the fan-out over no package gives no result, and the run goes on.
        var (status, variables) = await RunAsync("run = Proof.Take(run, \"items\", packages, returned); ProcessingOptions:two = Grid.Replicas(2); "
                                                 + "packages = Proof.Plan(run, \"repairs\"); returned = Grid.ForEach(package in packages, two) => Proof.CheckBatch(package); run = Proof.Take(run, \"repairs\", packages, returned); }");
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);

        var ledger = await ProofLedger.OpenAsync((Guid)variables["run"].Value!, m_engine.Blobs);
        Assert.Multiple(() =>
        {
            Assert.That(ledger.Data.Sections.Select(section => (section.Word, section.Packages, section.Results)), Is.EqualTo(new[] { ("items", 2, 2), ("repairs", 0, 0) }));
            Assert.That((IEnumerable)variables["packages"].Value!, Is.Empty);
        });
        m_engine.AssertNoLeak([]);
    }

    #endregion

    #region Refusal Tests

    [TestCase("run = Proof.Take(run, \"itmes\", packages, returned); }", "Parameter 'FanOut' is none of its words: items, repairs, rechecks, disputes, challenges, rechallenges, confirmations, reconfirmations, reviews.")]
    [TestCase("run = Proof.Take(run, \"repairs\", packages, returned); }", "The run's next fan-out is 'items', not 'repairs'.")]
    [TestCase("run = Proof.Take(items, \"items\", packages, returned); }", "The run's ledger cannot be used: it is no ledger of a run.")]
    [TestCase("packages = Proof.Plan(run, \"repairs\"); }", "The run's next fan-out is 'items', not 'repairs'.")]
    [TestCase("packages = Proof.Plan(run, \"items\"); }", "Parameter 'FanOut' is none of its words: repairs, rechecks, disputes, challenges, rechallenges, confirmations, reconfirmations, reviews.")]
    [TestCase("run = Proof.Settle(run); }", "The run cannot be settled yet: its next fan-out is 'items'.")]
    [TestCase("run = Proof.Settle(items); }", "The run's ledger cannot be used: it is no ledger of a run.")]
    [TestCase("Blob:report = Proof.Collect(run, \"report\"); }", "The run is not settled yet")]
    [TestCase("Blob:report = Proof.Collect(run, \"rapport\"); }", "Parameter 'Document' is none of its words: results, report, integrity, provenance.")]
    [TestCase("ProofResultBatchCollection:other = Proof.Forget(returned); }", "Proof.Forget empties the variable it is given")]
    public async Task ACallOutOfPlaceEndsTheJobInWordsTest(string script, string words)
    {
        var (status, _) = await RunAsync(script);

        Assert.That((status.Result, status.Message), Is.EqualTo((WitProcessingResult.Failed, status.Message)));
        Assert.That(status.Message, Does.Contain(words));
    }

    [TestCase("run = Proof.Take(run, packages, returned); }")]
    [TestCase("run = Proof.Take(run, 5, packages, returned); }")]
    [TestCase("run = Proof.Take(\"run\", \"items\", packages, returned); }")]
    [TestCase("run = Proof.Begin(items); }")]
    [TestCase("returned = Proof.Forget(); }")]
    [TestCase("run = Proof.Settle(); }")]
    [TestCase("run = Proof.Settle(run, items); }")]
    [TestCase("Blob:report = Proof.Collect(run); }")]
    public void ACallOfAnotherFormIsRefusedBeforeAnythingRunsTest(string script)
    {
        Assert.That(() => m_engine.Engine.Compile(HEAD + script), Throws.Exception);
        Assert.That(m_engine.Nodes.Given, Is.Empty);
    }

    #endregion

    #region Tools

    private Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> RunAsync(string script)
    {
        return m_engine.TextAsync(HEAD + script, m_items, new ProofCheckOptionsData());
    }

    #endregion
}
