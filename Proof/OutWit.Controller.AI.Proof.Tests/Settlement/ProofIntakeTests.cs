using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What the server takes of what came back for a fan-out: whose answer a result is, which results are nobody's
/// and why, how many answers a package may have, whose failure a failure is, and that nothing that is written
/// follows from the order in which anything came back.
/// </summary>
[TestFixture]
public sealed class ProofIntakeTests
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

    #region Answer Tests

    [Test]
    public async Task AnHonestFanOutIsTakenWholeTest()
    {
        var items = ProofNodeRig.Items(5);
        ProofBatchData[] sent = [await m_run.PackageAsync([items[0], items[2], items[4]]), await m_run.PackageAsync([items[1], items[3]])];
        var returned = new[] { await m_run.CheckAsync(sent[1]), await m_run.CheckAsync(sent[0]) };

        var (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, sent, returned);

        Assert.Multiple(() =>
        {
            Assert.That((section.Word, section.Packages, section.Entries, section.Results, section.Bound), Is.EqualTo(("items", 2, 5, 2, 2)));
            Assert.That((section.Complete, section.Unanswered, section.Rows, section.Answered, section.Faulted), Is.EqualTo((2, 0, 5, 5, 0)));
            Assert.That((section.Rejected.Count, section.Faults.Count, section.Failures.Count), Is.EqualTo((0, 0, 0)));
            Assert.That((section.SentBytes, section.ReturnedBytes, section.FetchedBytes), Is.EqualTo((sent.Sum(package => package.EntriesBytes), returned.Sum(result => result.SizeBytes), 0L)));
            Assert.That(section.ExportedBytes, Is.EqualTo(items.Sum(item => ProofRunRows.Export($"item {item.Index}").BlobBytes)), "what the rows say their exports took");

            Assert.That(records.Select(record => record.Index), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }), "in the set's order, whatever package they came in");
            foreach (var record in records)
            {
                Assert.That((record.Fate, record.Surplus, record.Key, record.Asked, record.Copies.Count), Is.EqualTo(("", false, "", (ProofConfirmEntryData?)null, 1)));
                Assert.That((record.Copies[0].Bound, record.Copies[0].Check!.Row.Verdict), Is.EqualTo((true, ProofResultWords.ACCEPTED)));
                Assert.That((record.Copies[0].Check!.Row.Ticket, record.Copies[0].Check!.Row.Id, record.Copies[0].Check!.Row.Seconds), Is.EqualTo(("", "", (double?)null)), "neither the ticket nor a time is kept");
            }
        });
    }

    [Test]
    public async Task ResultsThatAnswerNothingAreNobodysAnswerTest()
    {
        var items = ProofNodeRig.Items(3);
        ProofBatchData[] sent = [await m_run.PackageAsync([items[0]]), await m_run.PackageAsync([items[1]]), await m_run.PackageAsync([items[2]])];

        // One under a ticket nobody was given, one under another package's, and one that answers its own.
        var stranger = ProofRunRig.Bound(sent[0], await m_run.AnswerAsync(ProofPackageKind.Rows, ProofTickets.New(), [ProofRunRows.Check("", items[0])]));
        var other = ProofRunRig.Bound(sent[1], await m_run.AnswerAsync(ProofPackageKind.Rows, sent[2].Ticket, [ProofRunRows.Check(sent[2].Ticket, items[2])]));
        var own = await m_run.CheckAsync(sent[2], item => ProofRunRows.Check(sent[2].Ticket, item, ProofResultWords.REJECTED));

        var (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, sent, [stranger, other, own, null]);

        Assert.Multiple(() =>
        {
            Assert.That(Words(section.Rejected), Is.EqualTo("unknown_ticket 1, other_package 1"));
            Assert.That(records.Select(record => record.Fate), Is.EqualTo(new[] { ProofRunRefusals.UNKNOWN_TICKET, ProofRunRefusals.OTHER_PACKAGE, "" }));
            Assert.That(records.Select(record => record.Copies.Count), Is.EqualTo(new[] { 0, 0, 1 }));
            Assert.That(records[2].Copies[0].Check!.Row.Verdict, Is.EqualTo(ProofResultWords.REJECTED), "the package another node answered under its ticket has its own answer alone");
            Assert.That((section.Results, section.Unanswered, section.Answered), Is.EqualTo((3, 2, 1)));
        });
    }

    [Test]
    public async Task AResultThePlatformSaidNothingOfIsTakenByItsTicketAndIsNotBoundTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(1));
        var answer = await m_run.CheckAsync(sent);

        // A copy is another object: what the platform said of the first one does not hold of it.
        var (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [answer.Clone()]);

        Assert.That((section.Bound, section.Answered, records[0].Copies[0].Bound), Is.EqualTo((0, 1, false)));
    }

    [Test]
    public async Task AResultToldForTwoPackagesAnswersNeitherTest()
    {
        var items = ProofNodeRig.Items(2);
        ProofBatchData[] sent = [await m_run.PackageAsync([items[0]]), await m_run.PackageAsync([items[1]])];
        var answer = ProofRunRig.Bound(sent[1], await m_run.CheckAsync(sent[0]));

        var (section, _) = await m_run.IntakeAsync(ProofFanOut.ITEMS, sent, [answer]);

        Assert.That((Words(section.Rejected), section.Answered), Is.EqualTo(("other_package 1", 0)));
    }

    [Test]
    public async Task AFaultIsNoAnswerAndItsCodeIsThePackagesFateTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        var (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], []);
        Assert.That((section.Unanswered, section.Faulted, records[0].Fate), Is.EqualTo((1, 0, ProofRunRefusals.NO_ANSWER)), "nothing came back");

        (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [ProofRunRig.Fault(sent, ProofResultWords.UPLOAD_FAILED)]);
        Assert.That((Words(section.Faults), section.Rejected.Count, records[0].Fate), Is.EqualTo(("upload_failed 1", 0, ProofResultWords.UPLOAD_FAILED)));
    }

    [Test]
    public async Task AFaultNamesACodeOfTheListAndNothingOfAnAnswerTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        var strange = new[]
        {
            Change(sent, fault => fault.FaultCode = "gave_up"), Change(sent, fault => fault.FaultCode = null!), Change(sent, fault => fault.ResultCount = 2),
            Change(sent, fault => fault.Sha256 = new string('a', 64)), Change(sent, fault => fault.ResultsBlobId = Guid.NewGuid()), Change(sent, fault => fault.FaultMessage = new string('x', 2_000)),
            Change(sent, fault => fault.FaultMessage = "it failed in C:" + (char)92 + "Users" + (char)92 + "somebody"), Change(sent, fault => fault.FaultMessage = null!),
            Change(sent, fault => fault.ExportBlobIds = [Guid.NewGuid()])
        };

        var (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [ProofRunRig.Fault(sent, ProofResultWords.UPLOAD_FAILED), .. strange]);

        Assert.That((Words(section.Faults), Words(section.Rejected)), Is.EqualTo(("upload_failed 1", $"content {strange.Length}")));
        Assert.That(records.Select(record => record.Fate), Is.All.EqualTo(ProofRunRefusals.CONTENT), "the word most of them say");
    }

    [Test]
    public async Task TwoFaultsOfOnePackageSayThatTwoMachinesCouldNotWorkOnItTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2), ProofFanOut.REPAIRS);

        var one = await m_run.IntakeAsync(ProofFanOut.REPAIRS, [sent], [ProofRunRig.Fault(sent, ProofResultWords.VERSION_MISMATCH)]);
        var two = await m_run.IntakeAsync(ProofFanOut.REPAIRS, [sent], [ProofRunRig.Fault(sent, ProofResultWords.VERSION_MISMATCH), ProofRunRig.Fault(sent, ProofResultWords.DISK_INSUFFICIENT)]);
        var answered = await m_run.IntakeAsync(ProofFanOut.REPAIRS, [sent],
            [ProofRunRig.Fault(sent, ProofResultWords.VERSION_MISMATCH), ProofRunRig.Fault(sent, ProofResultWords.VERSION_MISMATCH), await m_run.CheckAsync(sent)]);

        Assert.Multiple(() =>
        {
            Assert.That((one.Section.Faulted, two.Section.Faulted, answered.Section.Faulted), Is.EqualTo((0, 1, 0)));
            Assert.That(two.Records[0].Fate, Is.EqualTo(ProofResultWords.VERSION_MISMATCH), "said as often as the other, and before it in the list");
        });
    }

    #endregion

    #region Copy Tests

    [Test]
    public async Task OneBlobTwiceIsOneAnswerTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2), ProofFanOut.REPAIRS);
        var answer = await m_run.CheckAsync(sent);

        var (section, records) = await m_run.IntakeAsync(ProofFanOut.REPAIRS, [sent], [answer, ProofRunRig.Bound(sent, answer.Clone())]);

        Assert.That((Words(section.Rejected), records[0].Copies.Count, section.Complete, records[0].Fate), Is.EqualTo(("duplicate 1", 1, 0, ProofRunRefusals.DUPLICATE)));
    }

    [Test]
    public async Task AnswersMoreThanWereAskedAreMarkedWhileMoreMachinesCanBeAskedTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2), ProofFanOut.REPAIRS);
        var answers = new[] { await m_run.CheckAsync(sent), await m_run.CheckAsync(sent), await m_run.CheckAsync(sent), await m_run.CheckAsync(sent) };

        var asked = await m_run.IntakeAsync(ProofFanOut.REPAIRS, [sent], answers[..2]);
        var more = await m_run.IntakeAsync(ProofFanOut.REPAIRS, [sent], answers);

        Assert.Multiple(() =>
        {
            Assert.That(asked.Records.Select(record => (record.Surplus, record.Copies.Count)), Is.All.EqualTo((false, 2)));
            Assert.That(more.Records.Select(record => (record.Surplus, record.Copies.Count)), Is.All.EqualTo((true, 3)), "one more says that there are too many; the others are not read");
            Assert.That((Words(more.Section.Rejected), more.Section.Rows), Is.EqualTo(("surplus 1", 6)));
        });
    }

    [Test]
    public async Task InTheLastRoundNoneOfTooManyAnswersCountsTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2), ProofFanOut.DISPUTES);
        var answers = new List<ProofResultBatchData>();
        for (var answer = 0; answer < 4; answer++)
            answers.Add(await m_run.CheckAsync(sent));

        var three = await m_run.IntakeAsync(ProofFanOut.DISPUTES, [sent], answers[..3]);
        var four = await m_run.IntakeAsync(ProofFanOut.DISPUTES, [sent], answers);

        Assert.Multiple(() =>
        {
            Assert.That(three.Records.Select(record => record.Copies.Count), Is.All.EqualTo(3));
            Assert.That(four.Records.Select(record => (record.Copies.Count, record.Surplus, record.Fate)), Is.All.EqualTo((0, false, ProofRunWords.SURPLUS)));
            Assert.That((Words(four.Section.Rejected), four.Section.Rows, four.Section.Unanswered), Is.EqualTo(("surplus 4", 0, 1)));
        });
    }

    #endregion

    #region Order Tests

    [Test]
    public async Task TheOrderOfArrivalChangesNoByteTest()
    {
        var items = ProofNodeRig.Items(40);
        var sent = new List<ProofBatchData>();
        foreach (var part in items.Chunk(8))
            sent.Add(await m_run.PackageAsync(part, ProofFanOut.DISPUTES));

        // Every package has answers that differ and a refused result; one of them has a fault as well.
        var returned = new List<ProofResultBatchData>();
        foreach (var (package, at) in sent.Select((package, at) => (package, at)))
        {
            returned.Add(await m_run.CheckAsync(package));
            returned.Add(await m_run.CheckAsync(package, item => ProofRunRows.Check(package.Ticket, item, item.Index % 2 == 0 ? ProofResultWords.REJECTED : ProofResultWords.BUDGET)));
            returned.Add(at == 2 ? ProofRunRig.Fault(package, ProofResultWords.DISK_INSUFFICIENT) : await m_run.CheckAsync(package));
            returned.Add(await m_run.AnswerAsync(ProofPackageKind.Rows, package.Ticket, [ProofRunRows.Check(package.Ticket, items[0])]));
        }

        var first = await m_run.IntakeAsync(ProofFanOut.DISPUTES, sent, returned);
        var image = m_run.Image;
        var random = new Random(7);
        for (var shuffle = 0; shuffle < 8; shuffle++)
        {
            var again = await m_run.IntakeAsync(ProofFanOut.DISPUTES, sent, returned.OrderBy(_ => random.Next()).ToList());
            Assert.That(m_run.Image, Is.EqualTo(image), "the records are the same bytes");

            again.Section.BlobId = first.Section.BlobId;
            Assert.That(again.Section.Is(first.Section), Is.True, "and so is what is counted");
        }

        Assert.That(first.Records.Select(record => record.Copies.Count).Distinct(), Is.EquivalentTo(new[] { 2, 3 }));
    }

    [Test]
    public async Task TheAnswersToAnItemStandInAnOrderOfTheirOwnWhateverPackageTheyCameInTest()
    {
        // The same two answers to every item, cut into packages in three ways, each with tickets of its own: the order
        // of two results of a package by their bytes is another one every time, and says nothing about an item. Of a
        // record only the package it came in differs.
        var items = ProofNodeRig.Items(24);
        var images = new List<byte[]>();
        foreach (var size in new[] { 24, 5, 1 })
        {
            var sent = new List<ProofBatchData>();
            var returned = new List<ProofResultBatchData>();
            foreach (var part in items.Chunk(size))
            {
                var package = await m_run.PackageAsync(part, ProofFanOut.RECHECKS);
                sent.Add(package);
                for (var machine = 0; machine < 2; machine++)
                {
                    var other = machine;
                    returned.Add(await m_run.CheckAsync(package, item => ProofRunRows.Check(package.Ticket, item, item.Index % 2 == other ? ProofResultWords.REJECTED : ProofResultWords.BUDGET)));
                }
            }

            var (_, records) = await m_run.IntakeAsync(ProofFanOut.RECHECKS, sent, returned);
            images.Add([.. records.SelectMany(record => MemoryPackSerializer.Serialize(record.Copies))]);
        }

        Assert.That(images, Is.All.EqualTo(images[0]), "the answers are the same bytes");
    }

    #endregion

    #region Failure Tests

    [Test]
    public async Task WhateverTheBlobServiceDoesWithANodesBlobIsThatResultsFailureTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        foreach (var failure in new Exception[] { new IOException("gone"), new TimeoutException(), new InvalidOperationException(), new NullReferenceException(), new UnauthorizedAccessException() })
        {
            var answer = await m_run.CheckAsync(sent);
            m_run.Blobs.BeforeDownload = blob => blob == answer.ResultsBlobId ? throw failure : Task.CompletedTask;
            var (section, records) = await m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [answer]);
            Assert.That((Words(section.Rejected), records[0].Fate), Is.EqualTo(("unreadable 1", ProofRunRefusals.UNREADABLE)), failure.GetType().Name);
        }
    }

    [Test]
    public async Task AFailureOfTheServersOwnFilesEndsTheIntakeAndItCanBeRunAgainTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        var answer = await m_run.CheckAsync(sent);

        m_run.Blobs.BeforeDownload = blob => blob == sent.EntriesBlobId ? throw new IOException("the disk is gone") : Task.CompletedTask;
        Assert.ThrowsAsync<IOException>(() => m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [answer]));
        Assert.That(Directory.GetFiles(m_run.Folder), Is.Empty, "nothing is left behind");

        m_run.Blobs.BeforeDownload = null;
        var (section, _) = await m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [answer]);
        Assert.That(section.Answered, Is.EqualTo(2));
    }

    [Test]
    public async Task APackageOfTheServersThatWasChangedIsItsOwnFailureInWordsTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        var answer = await m_run.CheckAsync(sent);
        m_run.Blobs.Overwrite(sent.EntriesBlobId, [1, 2, 3]);

        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => m_run.IntakeAsync(ProofFanOut.ITEMS, [sent], [answer]))!;
        Assert.That(failure.Message, Does.StartWith("A package the server sent cannot be read again"));
    }

    [Test]
    public async Task PackagesOfAnotherFanOutAreAMistakeOfTheScriptTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        var other = sent.Clone();
        other.Options!.HardCapSeconds++;
        var old = sent.Clone();
        old.RequiredControllerVersion = "0.1.0";

        Assert.Multiple(() =>
        {
            foreach (var packages in new ProofBatchData?[][] { [sent, sent], [null], [other], [old] })
                Assert.That(Assert.ThrowsAsync<InvalidOperationException>(() => m_run.IntakeAsync(ProofFanOut.ITEMS, packages, []))!.Message, Does.Contain("'items'"));

            Assert.ThrowsAsync<InvalidOperationException>(() => m_run.IntakeAsync(ProofFanOut.CHALLENGES, [sent], []));
        });
    }

    [Test]
    public async Task ACancelledJobEndsTheIntakeTest()
    {
        var sent = await m_run.PackageAsync(ProofNodeRig.Items(2));
        var answer = await m_run.CheckAsync(sent);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.ThrowsAsync<OperationCanceledException>(() =>
            new ProofIntake(ProofFanOut.ITEMS, m_run.Options, m_run.Blobs).RunAsync([sent], [answer], m_run.Folder, Path.Combine(m_run.Folder, "records"), cancelled.Token));
    }

    #endregion

    #region Tools

    private static ProofResultBatchData Change(ProofBatchData package, Action<ProofResultBatchData> change)
    {
        var fault = ProofRunRig.Fault(package, ProofResultWords.UPLOAD_FAILED);
        change(fault);
        return fault;
    }

    private static string Words(IEnumerable<ProofCountData> counts)
    {
        return string.Join(", ", counts.Select(count => $"{count.Name} {count.Count}"));
    }

    #endregion
}
