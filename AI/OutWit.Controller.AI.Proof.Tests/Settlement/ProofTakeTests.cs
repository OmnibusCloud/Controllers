using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What <c>Proof.Take</c> adds to the reading of results: the run nobody could work for ends in words, the person
/// who started it reads how many items have an answer, and a failed call can be made again.
/// </summary>
[TestFixture]
public sealed class ProofTakeTests
{
    #region Fields

    private ProofRunRig m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_run = new ProofRunRig();
    }

    [TearDown]
    public void TearDown()
    {
        m_run.Dispose();
    }

    #endregion

    #region Fault Tests

    [TestCase(ProofResultWords.VERSION_MISMATCH, "run another version of the Proof controller than the server")]
    [TestCase(ProofResultWords.PACKAGE_HASH_MISMATCH, "It is a fault of the Proof controller on the server")]
    [TestCase(ProofResultWords.DISK_INSUFFICIENT, "The machines could not do such work now")]
    public void ARunNobodyCouldWorkForEndsInWordsTest(string code, string words)
    {
        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(code, code, code))!;

        Assert.That(failure.Message, Does.StartWith($"No machine could work on this run: not one of its 2 items has an answer, and every package came back with a fault, twice ({code}: 3).").And.Contains(words));
    }

    [Test]
    public void FaultsOfTwoKindsAreSaidTogetherTest()
    {
        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(ProofResultWords.VERSION_MISMATCH, ProofResultWords.DOWNLOAD_FAILED, ProofResultWords.VERSION_MISMATCH))!;

        Assert.That(failure.Message, Does.Contain("(version_mismatch: 2, download_failed: 1)").And.Contains("Some of it is the server's matter and some the machines'"));
    }

    [Test]
    public async Task OneMachinesWordDoesNotEndARunTest()
    {
        // A pool of one: a repair package has one result, and the documents say what it said.
        var section = await RunAsync(ProofResultWords.VERSION_MISMATCH, ProofResultWords.VERSION_MISMATCH);
        Assert.That((section.Unanswered, section.Faulted), Is.EqualTo((1, 0)));
    }

    [Test]
    public async Task ARunWithOneAnswerOrOneRefusedResultGoesOnTest()
    {
        var items = ProofNodeRig.Items(2);
        var sent = await m_run.PackageAsync(items);
        var repair = await m_run.PackageAsync(items, ProofFanOut.REPAIRS);
        ProofResultBatchData[] faults = [ProofRunRig.Fault(repair, ProofResultWords.VERSION_MISMATCH), ProofRunRig.Fault(repair, ProofResultWords.VERSION_MISMATCH)];

        // A machine whose rows say that Lean could not be had did take the package.
        var rows = await m_run.CheckAsync(sent, item => ProofRunRows.Check(sent.Ticket, item, execution: ProofResultWords.UNAVAILABLE));
        var (run, _) = await m_run.TakeAsync(await m_run.BeginAsync(), ProofFanOut.ITEMS, [sent], [rows]);
        Assert.That((await m_run.TakeAsync(run, ProofFanOut.REPAIRS, [repair], faults)).Section.Faulted, Is.EqualTo(1));

        var broken = ProofRunRig.Fault(sent, "nothing known");
        (run, _) = await m_run.TakeAsync(await m_run.BeginAsync(), ProofFanOut.ITEMS, [sent], [broken]);
        Assert.That((await m_run.TakeAsync(run, ProofFanOut.REPAIRS, [repair], faults)).Section.Faulted, Is.EqualTo(1));
    }

    [Test]
    public void EveryFaultOfANodeIsTheServersOrTheMachinesTest()
    {
        Assert.That(ProofRunFaults.OF_THE_SERVER, Is.SubsetOf(ProofResultWords.NODE_FAULTS));
        Assert.That(ProofResultWords.NODE_FAULTS.Except(ProofRunFaults.OF_THE_SERVER), Is.EqualTo(new[]
        {
            ProofResultWords.MEMORY_INSUFFICIENT, ProofResultWords.DISK_INSUFFICIENT, ProofResultWords.TOOLCHAIN_UNAVAILABLE, ProofResultWords.PROFILE_UNAVAILABLE, ProofResultWords.DOWNLOAD_FAILED,
            ProofResultWords.UPLOAD_FAILED
        }));
    }

    #endregion

    #region Progress Tests

    [Test]
    public async Task ThePersonReadsHowManyItemsHaveAnAnswerTest()
    {
        var items = ProofNodeRig.Items(3);
        ProofBatchData[] sent = [await m_run.PackageAsync([items[0], items[1]]), await m_run.PackageAsync([items[2]])];
        var (run, _) = await m_run.TakeAsync(await m_run.BeginAsync(), ProofFanOut.ITEMS, sent, [await m_run.CheckAsync(sent[0])]);

        var repair = await m_run.PackageAsync([items[2]], ProofFanOut.REPAIRS);
        (run, _) = await m_run.TakeAsync(run, ProofFanOut.REPAIRS, [repair], [await m_run.CheckAsync(repair), await m_run.CheckAsync(repair)]);
        await m_run.TakeAsync(run, ProofFanOut.RECHECKS, [], []);

        Assert.That(m_run.Stages, Is.EqualTo(new[]
        {
            "step 1 of 7, checking the items: reading what came back",
            "step 1 of 7, checking the items: 2 of 3 items have an answer",
            "step 2 of 7, checking again what came back without an answer: reading what came back",
            "step 2 of 7, checking again what came back without an answer: 3 of 3 items have an answer",
            "step 3 of 7, checking a sample of the rejected items again: reading what came back",
            "step 3 of 7, checking a sample of the rejected items again: nothing to do"
        }));
    }

    #endregion

    #region Again Tests

    [Test]
    public async Task ATakeThatFailedCanBeRunAgainOverTheSameLedgerTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        ProofResultBatchData[] returned = [await m_run.CheckAsync(sent)];
        var run = await m_run.BeginAsync();

        m_run.Blobs.BeforeUpload = _ => throw new IOException("the disk is full");
        Assert.ThrowsAsync<IOException>(() => m_run.TakeAsync(run, ProofFanOut.ITEMS, [sent], returned));

        m_run.Blobs.BeforeUpload = null;
        var first = await m_run.TakeAsync(run, ProofFanOut.ITEMS, [sent], returned);
        var second = await m_run.TakeAsync(run, ProofFanOut.ITEMS, [sent], returned);
        Assert.That((first.Section.Answered, second.Section.Answered, second.Section.Sha256), Is.EqualTo((2, 2, first.Section.Sha256)), "what came back is read as it was the first time");
    }

    #endregion

    #region Tools

    /// <summary>A run of one package whose first answer is the first fault and whose repair's are the others.</summary>
    private async Task<ProofLedgerSectionData> RunAsync(string first, params string[] repairs)
    {
        var items = ProofNodeRig.Items(2);
        var sent = await m_run.PackageAsync(items);
        var (run, _) = await m_run.TakeAsync(await m_run.BeginAsync(), ProofFanOut.ITEMS, [sent], [ProofRunRig.Fault(sent, first)]);

        var repair = await m_run.PackageAsync(items, ProofFanOut.REPAIRS);
        return (await m_run.TakeAsync(run, ProofFanOut.REPAIRS, [repair], [.. repairs.Select(code => ProofRunRig.Fault(repair, code))])).Section;
    }

    #endregion
}
