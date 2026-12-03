using System.Diagnostics;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A package a node cannot work on: it comes back with the code of why and no blob, and what a machine
/// cannot use is never fetched. An item that fails on its own is never that. A cancel ends what runs. And
/// nothing of any of it names the machine.
/// </summary>
[TestFixture]
public sealed class ProofPackageTaskFaultTests
{
    #region Machine Tests

    [Test]
    public async Task AMachineThatCanNeverHoldTheProfileFetchesNothingTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));

        var result = await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(2)));

        Refused(result, ProofResultWords.MEMORY_INSUFFICIENT);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Blobs.Downloads, Is.Zero, "not the package");
            Assert.That(rig.Server.Requests, Is.Empty, "and nothing of the profile");
            Assert.That(rig.Log.Text, Does.Contain("5.0 GiB").Or.Contain("5 GiB"), "the log says what the machine has");
        });
    }

    [Test]
    public async Task AMachineThatIsFullNowRefusesWhenNothingOfOursWillGiveMemoryBackTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 64, available: 2));

        Refused(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(2))), ProofResultWords.MEMORY_INSUFFICIENT);
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task AMachineThatOurOwnWorkFillsLetsThePackageWaitTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 1, total: 64, available: 60));
        var share = rig.Node.Admission.Enter();
        rig.Machine.Machine = ProofDegreeFake.Linux(cores: 1, total: 64, available: 2);

        var running = rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)));
        await Task.Delay(300);
        Assert.That(running.IsCompleted, Is.False, "it waits for the share");
        rig.Machine.Machine = ProofDegreeFake.Linux(cores: 1, total: 64, available: 60);
        share.Dispose();

        Assert.That((await running).FaultCode, Is.Empty);
    }

    [Test]
    public async Task ADiskWithoutRoomForTheWorkIsSaidTest()
    {
        using var rig = new ProofNodeRig();
        await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)));
        rig.Free = ProofPackageTask<ProofItemData>.LEAST_DISK - 1;
        Refused(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1))), ProofResultWords.DISK_INSUFFICIENT);

        rig.Free = ProofPackageTask<ProofItemData>.LEAST_DISK;
        Assert.That((await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)))).FaultCode, Is.Empty);
    }

    #endregion

    #region Preparation Tests

    [Test]
    public async Task AToolchainThatCannotBeHadIsSaidTest()
    {
        using var rig = new ProofNodeRig();
        rig.Tools.Before = (_, _) => throw new InvalidOperationException("nothing is built before a toolchain is there");
        rig.Server.Serve("toolchain-1", new ProofProfileServerFile([1, 2, 3]));

        Refused(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1))), ProofResultWords.TOOLCHAIN_UNAVAILABLE);
        Assert.That(rig.Lean.Checks, Is.Empty);
    }

    [TestCase("Unpack")]
    [TestCase("BuildModule")]
    [TestCase("BuildLoop")]
    public async Task AProfileThatCannotBeMadeIsSaidTest(string program)
    {
        using var rig = new ProofNodeRig();
        rig.Tools.Before = (name, _) => name == program ? "it ended with 1" : null;

        Refused(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1))), ProofResultWords.PROFILE_UNAVAILABLE);
        Assert.That(rig.Lean.Checks, Is.Empty);

        rig.Tools.Before = null;
        Assert.That((await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)))).FaultCode, Is.Empty, "the next package makes it");
    }

    #endregion

    #region Item Tests

    [TestCase(nameof(ProofCheckCause.NotAdmitted), ProofResultWords.MEMORY_INSUFFICIENT)]
    [TestCase(nameof(ProofCheckCause.NotStarted), ProofResultWords.TOOLCHAIN_UNAVAILABLE)]
    [TestCase(nameof(ProofCheckCause.ProfileNotLoaded), ProofResultWords.PROFILE_UNAVAILABLE)]
    public async Task WhenLeanCouldBeHadForNoItemThePackageSaysWhyTest(string cause, string code)
    {
        using var rig = new ProofNodeRig();
        var why = Enum.Parse<ProofCheckCause>(cause);
        rig.Lean.Judge = _ => ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, why);

        Refused(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(3))), code);
    }

    [TestCase(nameof(ProofCheckCause.NotAdmitted), ProofResultWords.NONE)]
    [TestCase(nameof(ProofCheckCause.NotStarted), ProofResultWords.NONE)]
    [TestCase(nameof(ProofCheckCause.ProfileNotLoaded), ProofResultWords.FRESH)]
    public async Task WhenItCouldNotBeHadForSomeTheyAreRowsTest(string cause, string path)
    {
        using var rig = new ProofNodeRig();
        var why = Enum.Parse<ProofCheckCause>(cause);
        rig.Lean.Judge = index => index == 1 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, why) : null;

        var rows = rig.Rows<ProofCheckRowData>(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(3))), ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(rows[1].Row.Execution, Is.EqualTo(ProofResultWords.UNAVAILABLE));
            Assert.That(rows[1].Row.Verdict, Is.EqualTo(ProofResultWords.UNDETERMINED));
            Assert.That(rows[1].Row.Path, Is.EqualTo(path));
            Assert.That(rows.Where(row => row.Row.Index != 1).Select(row => row.Row.Execution), Has.All.EqualTo(ProofResultWords.COMPLETED));
        });
    }

    [Test]
    public async Task APackageWhoseEveryItemCrashedIsAnsweredTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Judge = _ => ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, ProofCheckCause.Signal);

        var rows = rig.Rows<ProofCheckRowData>(await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(2))), ProofPackageKind.Rows);
        Assert.That(rows.Select(row => row.Row.Execution), Has.All.EqualTo(ProofResultWords.CRASHED), "the items' own doing, whatever it is, is a row");
    }

    #endregion

    #region Blob Tests

    [Test]
    public async Task ABlobThatIsNotTheOneNamedIsRefusedBeforeTheProfileIsFetchedTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(2));
        var bytes = await File.ReadAllBytesAsync(rig.Blobs.PathOf(package.EntriesBlobId));
        bytes[^1] ^= 1;
        rig.Blobs.Overwrite(package.EntriesBlobId, bytes);

        Refused(await rig.CheckAsync(package), ProofResultWords.PACKAGE_HASH_MISMATCH);
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task ABlobOfOtherEntriesIsRefusedTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(2));
        package.IndexDigest = ProofTickets.IndexDigest([0, 2]);
        Refused(await rig.CheckAsync(package), ProofResultWords.PACKAGE_MISMATCH);

        var items = ProofNodeRig.Items(2);
        items[1].Index = 0;
        var twice = await rig.ItemsAsync(items);
        Refused(await rig.CheckAsync(twice), ProofResultWords.PACKAGE_MISMATCH);

        var counted = await rig.ItemsAsync(ProofNodeRig.Items(2));
        counted.EntryCount = 3;
        Refused(await rig.CheckAsync(counted), ProofResultWords.PACKAGE_MISMATCH);
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task APackageOfAnotherKindIsRefusedTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.PackageAsync(ProofPackageKind.Challenges, ProofResultWords.CHECK, [new ProofChallengeEntryData()], entry => entry.Index);

        Refused(await rig.CheckAsync(package), ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public async Task ABlobThatCannotBeFetchedIsSaidAfterItsAttemptsTest()
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(1));
        rig.Blobs.BeforeDownload = _ => throw new IOException("the channel is broken at " + rig.In("a file"));

        Refused(await rig.CheckAsync(package), ProofResultWords.DOWNLOAD_FAILED);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Blobs.Downloads, Is.EqualTo(3), "the first attempt and one after each wait");
            Assert.That(rig.Server.Requests, Is.Empty);
        });
        ProofNodeLeaks.AssertNone(rig.Root, rig.Log.Lines.Select(line => line.Text));
    }

    [TestCase(".zst", TestName = "ABlobThatCannotBeSentIsSaidTest(export)")]
    [TestCase(".bin", TestName = "ABlobThatCannotBeSentIsSaidTest(rows)")]
    public async Task ABlobThatCannotBeSentIsSaidTest(string extension)
    {
        using var rig = new ProofNodeRig();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(1));
        rig.Blobs.BeforeUpload = path => path.EndsWith(extension, StringComparison.Ordinal) ? throw new IOException("no room for " + path) : Task.CompletedTask;

        Refused(await rig.CheckAsync(package), ProofResultWords.UPLOAD_FAILED);
        ProofNodeLeaks.AssertNone(rig.Root, rig.Log.Lines.Select(line => line.Text));
    }

    #endregion

    #region Cancel Tests

    [TestCase(3, TestName = "ACancelEndsThePackageTest(fresh)")]
    [TestCase(12, TestName = "ACancelEndsThePackageTest(pool)")]
    public async Task ACancelEndsThePackageTest(int count)
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Hold = true;
        using var cancel = new CancellationTokenSource();
        var package = await rig.ItemsAsync(ProofNodeRig.Items(count));

        var running = rig.CheckAsync(package, cancel.Token);
        Assert.That(await rig.Lean.Started.WaitAsync(TimeSpan.FromSeconds(30)), Is.True);
        var clock = Stopwatch.StartNew();
        await cancel.CancelAsync();

        Assert.That(async () => await running, Throws.InstanceOf<OperationCanceledException>());
        Assert.Multiple(() =>
        {
            Assert.That(clock.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
            Assert.That(rig.Lean.Running, Is.Zero, "nothing of it runs any more");
            Assert.That(rig.Node.Admission.Held, Is.Zero, "and no share is out");
            Assert.That(rig.Blobs.Count, Is.EqualTo(1), "nothing was sent");
        });

        rig.Lean.Hold = false;
        Assert.That((await rig.CheckAsync(package)).FaultCode, Is.Empty, "the node goes on with the next one");
    }

    [Test]
    public async Task ACancelDuringThePreparationEndsThePackageTest()
    {
        using var rig = new ProofNodeRig();
        using var cancel = new CancellationTokenSource();
        rig.Tools.Before = (_, token) =>
        {
            cancel.Cancel();
            token.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
            return "ended";
        };

        var package = await rig.ItemsAsync(ProofNodeRig.Items(1));
        Assert.That(async () => await rig.CheckAsync(package, cancel.Token), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(rig.Lean.Checks, Is.Empty);
    }

    [Test]
    public async Task MorePackagesThanTurnsWaitTheirTurnTest()
    {
        using var rig = new ProofNodeRig();
        using var cancel = new CancellationTokenSource();
        rig.Lean.Hold = true;
        var packages = new List<Task<ProofResultBatchData>>();
        for (var at = 0; at < ProofNode.TURNS + 2; at++)
            packages.Add(rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(1)), cancel.Token));

        for (var at = 0; at < ProofNode.TURNS; at++)
            Assert.That(await rig.Lean.Started.WaitAsync(TimeSpan.FromSeconds(30)), Is.True);

        Assert.That(await rig.Lean.Started.WaitAsync(TimeSpan.FromMilliseconds(300)), Is.False, "the others wait");
        await cancel.CancelAsync();
        foreach (var package in packages)
            Assert.That(async () => await package, Throws.InstanceOf<OperationCanceledException>());
    }

    #endregion

    #region Anonymity Tests

    [Test]
    public async Task NothingOfAPackageNamesTheMachineTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Unexported = index => index == 1;
        var package = await rig.ItemsAsync(ProofNodeRig.Items(3));
        var result = await rig.CheckAsync(package);
        var rows = rig.Rows<ProofCheckRowData>(result, ProofPackageKind.Rows);
        rig.Tools.Before = (_, _) => "it said: " + rig.Root;
        rig.Blobs.Overwrite(package.EntriesBlobId, [1]);
        var refused = await rig.CheckAsync(package);

        ProofNodeLeaks.AssertNone(rig.Root, [result.ToString(), refused.ToString(), refused.FaultMessage, .. rows.Select(row => row + " " + row.Row.Error?.Message), .. rig.Reports.Select(report => report.Stage), .. rig.Log.Lines.Select(line => line.Text)]);
    }

    #endregion

    #region Tools

    private static void Refused(ProofResultBatchData result, string code)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(code), result.FaultMessage);
            Assert.That(result.FaultMessage, Is.Not.Empty);
            Assert.That(result.ResultsBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(result.Ticket, Is.Not.Empty, "the host knows which package it was");
            Assert.That(result.ResultCount, Is.Zero);
        });
    }

    #endregion
}
