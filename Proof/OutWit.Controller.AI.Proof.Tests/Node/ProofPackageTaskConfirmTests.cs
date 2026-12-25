using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A package of confirmations on a node, the comparator stood in for: both exports are fetched, held to their
/// records and unpacked; the toolchain alone is made ready; a machine too small for the profile confirms all
/// the same; what is wrong with one candidate is that candidate's row.
/// </summary>
[TestFixture]
public sealed class ProofPackageTaskConfirmTests
{
    #region Row Tests

    [Test]
    public async Task EveryCandidateIsJudgedAgainstItsChallengeTest()
    {
        using var rig = new ProofNodeRig();
        var read = new List<(string, string)>();
        rig.Lean.Read = (solution, challenge) =>
        {
            lock (read)
                read.Add((solution, challenge));
        };
        var entries = Entries(rig, 3);
        var package = await PackageAsync(rig, entries);
        var downloads = rig.Blobs.Downloads;

        var result = await rig.ConfirmAsync(package);
        var rows = rig.Rows<ProofConfirmRowData>(result, ProofPackageKind.ConfirmationRows);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Index), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(rows.Select(row => row.Key), Is.EqualTo(entries.Select(entry => entry.Key)));
            Assert.That(rows.Select(row => row.Ticket), Has.All.EqualTo(package.Ticket));
            Assert.That(rows.Select(row => row.Result), Has.All.EqualTo(ProofRunWords.CONFIRMED));
            Assert.That(rows.Select(row => row.SolutionSha256), Is.EqualTo(entries.Select(entry => entry.Solution.Sha256)));
            Assert.That(rows.Select(row => row.ChallengeSha256), Is.EqualTo(entries.Select(entry => entry.Challenge.Sha256)));
            Assert.That(read.Select(pair => pair.Item1), Is.EquivalentTo(Enumerable.Range(0, 3).Select(index => ProofNodeLeanFake.ExportText($"solution {index}"))));
            Assert.That(read.Select(pair => pair.Item2), Has.All.EqualTo(ProofNodeLeanFake.ExportText("the challenge")));
            Assert.That(rig.Blobs.Downloads - downloads, Is.EqualTo(1 + 3 + 1), "the package, the candidates, and their one challenge once");
            Assert.That(rig.Left, Is.EqualTo(new[] { "rows.bin" }), "the challenge's file goes with its last candidate");
            Assert.That(rig.Reports.Last().Stage, Is.EqualTo("3/3 proofs confirmed"));
            Assert.That(result.PeakBytes, Is.EqualTo(2 << 20));
        });
    }

    [Test]
    public async Task AConfirmationNeedsTheToolchainAloneTest()
    {
        using var rig = new ProofNodeRig();
        await rig.ConfirmAsync(await PackageAsync(rig, Entries(rig, 1)));

        var setup = rig.Lean.Setups.Single();
        Assert.Multiple(() =>
        {
            Assert.That(rig.Server.Requests, Has.All.Contains("toolchain"));
            Assert.That(rig.Tools.Whiches, Is.EqualTo(1));
            Assert.That(rig.Tools.Loops + rig.Tools.Modules + rig.Tools.Unpacks, Is.Zero);
            Assert.That(setup.Tools, Has.Count.EqualTo(1), "the folder of what the comparator asks is ours, and the only one");
            Assert.That(setup.Tools.Single(), Does.StartWith(rig.In("store")));
        });
    }

    [Test]
    public async Task AMachineTooSmallForTheProfileConfirmsTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));
        var result = await rig.ConfirmAsync(await PackageAsync(rig, Entries(rig, 2)));

        Assert.That(rig.Rows<ProofConfirmRowData>(result, ProofPackageKind.ConfirmationRows).Select(row => row.Result), Has.All.EqualTo(ProofRunWords.CONFIRMED));
    }

    [Test]
    public async Task WhatTheComparatorComesToIsTheRowTest()
    {
        using var rig = new ProofNodeRig();
        var entries = Entries(rig, 3);
        rig.Lean.Confirmation = request => request.Solution.Sha256 switch
        {
            var sha256 when sha256 == entries[0].Solution.Sha256 => ProofNodeLeanFake.Confirmed(request, ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.COMPLETED),
            var sha256 when sha256 == entries[1].Solution.Sha256 => ProofNodeLeanFake.Confirmed(request, ProofResultWords.UNDETERMINED, ProofResultWords.TIMEOUT),
            _ => ProofNodeLeanFake.Confirmed(request, ProofResultWords.ACCEPTED, ProofResultWords.COMPLETED)
        };

        var result = await rig.ConfirmAsync(await PackageAsync(rig, entries));
        var rows = rig.Rows<ProofConfirmRowData>(result, ProofPackageKind.ConfirmationRows);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Result), Is.EqualTo(new[] { ProofRunWords.REFUSED, "", ProofRunWords.CONFIRMED }));
            Assert.That(rows.Select(row => row.Outcome), Is.EqualTo(new[] { ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.UNDETERMINED, ProofResultWords.ACCEPTED }));
            Assert.That(result.Kills, Is.EqualTo(1));
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public async Task WhatIsWrongWithOneCandidateIsItsRowAloneTest()
    {
        using var rig = new ProofNodeRig();
        var entries = Entries(rig, 6);
        entries[0].Key = new string('0', 64);
        rig.Blobs.Overwrite(entries[1].Solution.BlobId, "other bytes"u8.ToArray());
        entries[2].Solution.BlobId = Guid.NewGuid();
        entries[3].Solution.Bytes++;
        entries[4].ChallengeKey = new string('1', 64);

        var rows = rig.Rows<ProofConfirmRowData>(await rig.ConfirmAsync(await PackageAsync(rig, entries)), ProofPackageKind.ConfirmationRows);

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Refusal), Is.EqualTo(new[]
            {
                ProofResultWords.PACKAGE_MISMATCH, ProofResultWords.PACKAGE_HASH_MISMATCH, ProofResultWords.DOWNLOAD_FAILED, ProofRunRefusals.EXPORT_SIZE_MISMATCH, ProofResultWords.PACKAGE_MISMATCH, ""
            }));
            Assert.That(rows.Take(5).Select(row => row.Result), Has.All.Empty);
            Assert.That(rows.Take(5).Select(row => row.Execution), Has.All.EqualTo(ProofResultWords.NONE));
            Assert.That(rows.Take(5).Select(row => row.Message), Has.All.Not.Empty);
            Assert.That(rows[5].Result, Is.EqualTo(ProofRunWords.CONFIRMED));
            Assert.That(rig.Lean.Confirms, Has.Count.EqualTo(1));
        });
        ProofNodeLeaks.AssertNone(rig.Root, rows.Select(row => row.Message).Concat(rig.Log.Lines.Select(line => line.Text)));
    }

    [Test]
    public async Task AChallengeThatCannotBeFetchedIsEveryOneOfItsCandidatesTest()
    {
        using var rig = new ProofNodeRig();
        var entries = Entries(rig, 2);
        rig.Blobs.Overwrite(entries[0].Challenge.BlobId, "other bytes"u8.ToArray());

        var rows = rig.Rows<ProofConfirmRowData>(await rig.ConfirmAsync(await PackageAsync(rig, entries)), ProofPackageKind.ConfirmationRows);
        Assert.That(rows.Select(row => row.Refusal), Has.All.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
    }

    [Test]
    public async Task WhenNoExportCouldBeFetchedThePackageSaysSoTest()
    {
        using var rig = new ProofNodeRig();
        var entries = Entries(rig, 2);
        foreach (var entry in entries)
            entry.Solution.BlobId = Guid.NewGuid();

        Assert.That((await rig.ConfirmAsync(await PackageAsync(rig, entries))).FaultCode, Is.EqualTo(ProofResultWords.DOWNLOAD_FAILED));
    }

    [Test]
    public async Task AnEntryThatNamesNoExportIsAPackageNobodyMadeTest()
    {
        foreach (var spoil in new Action<ProofConfirmEntryData>[] { entry => entry.Theorem = "", entry => entry.Solution = null!, entry => entry.Challenge.Sha256 = "x", entry => entry.Key = null! })
        {
            using var rig = new ProofNodeRig();
            var entries = Entries(rig, 2);
            spoil(entries[1]);

            Assert.That((await rig.ConfirmAsync(await PackageAsync(rig, entries))).FaultCode, Is.EqualTo(ProofResultWords.PACKAGE_INVALID));
            Assert.That(rig.Server.Requests, Is.Empty);
        }
    }

    [Test]
    public async Task APackageThatDoesNotNameWhatItsEntriesNeedIsRefusedBeforeAnyExportIsFetchedTest()
    {
        foreach (var spoil in new Action<ProofBatchData>[]
                 {
                     package => package.ExportBlobIds = null,
                     package => package.ExportBlobIds!.Remove(package.ExportBlobIds[0]),
                     package => package.ExportBlobIds!.Remove(package.ExportBlobIds[1]),
                     package => package.ExportBlobIds![2] = Guid.NewGuid()
                 })
        {
            using var rig = new ProofNodeRig();
            var package = await PackageAsync(rig, Entries(rig, 2));
            Assert.That(package.ExportBlobIds, Has.Count.EqualTo(3), "the two candidates and their challenge");
            spoil(package);

            var result = await rig.ConfirmAsync(package);

            Assert.Multiple(() =>
            {
                Assert.That((result.FaultCode, result.ExportBlobIds), Is.EqualTo((ProofResultWords.PACKAGE_INVALID, (List<Guid>?)null)));
                Assert.That(rig.Blobs.Asked, Is.EqualTo(new[] { package.EntriesBlobId }), "the entries alone");
                Assert.That(rig.Server.Requests, Is.Empty);
            });
        }
    }

    [Test]
    public async Task EveryBlobAConfirmationAsksForIsNamedByItsPackageTest()
    {
        using var rig = new ProofNodeRig();
        var package = await PackageAsync(rig, Entries(rig, 3));
        var before = rig.Blobs.Ids;

        var result = await rig.ConfirmAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(rig.Blobs.Asked, Is.EquivalentTo(ProofTestBlobWalk.Find(package)));
            Assert.That(rig.Blobs.Ids.Except(before), Is.EquivalentTo(ProofTestBlobWalk.Find(result)));
            Assert.That(result.ExportBlobIds, Is.Null, "a confirmation makes no export");
        });
    }

    [Test]
    public async Task AMachineThatCannotHoldAComparatorFetchesNothingTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 2, available: 1));
        var package = await PackageAsync(rig, Entries(rig, 1));
        var downloads = rig.Blobs.Downloads;

        Assert.Multiple(async () =>
        {
            Assert.That((await rig.ConfirmAsync(package)).FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(rig.Blobs.Downloads, Is.EqualTo(downloads));
            Assert.That(rig.Server.Requests, Is.Empty);
        });
    }

    [Test]
    public async Task ACancelEndsTheConfirmationsTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Hold = true;
        using var cancel = new CancellationTokenSource();
        var running = rig.ConfirmAsync(await PackageAsync(rig, Entries(rig, 3)), cancel.Token);
        Assert.That(await rig.Lean.Started.WaitAsync(TimeSpan.FromSeconds(30)), Is.True);

        await cancel.CancelAsync();

        Assert.That(async () => await running.WaitAsync(TimeSpan.FromSeconds(5)), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(rig.Lean.Running, Is.Zero);
    }

    #endregion

    #region Tools

    private static Task<ProofBatchData> PackageAsync(ProofNodeRig rig, IReadOnlyCollection<ProofConfirmEntryData> entries)
    {
        return rig.PackageAsync(ProofPackageKind.Confirmations, ProofResultWords.CONFIRM, entries, entry => entry.Index);
    }

    /// <summary>Candidates of one challenge, their exports sent as another machine's check sends them.</summary>
    private static List<ProofConfirmEntryData> Entries(ProofNodeRig rig, int count)
    {
        var challengeKey = ProofProfileSample.Digest("the challenge"u8.ToArray());
        var challenge = Sent(rig, "the challenge");
        var entries = new List<ProofConfirmEntryData>();
        foreach (var index in Enumerable.Range(0, count))
        {
            var solution = Sent(rig, $"solution {index}");
            entries.Add(new ProofConfirmEntryData
            {
                Index = index,
                Key = ProofConfirmPolicy.STANDARD.ConfirmationKey(challengeKey, solution.Sha256),
                ChallengeKey = challengeKey,
                ChallengeExportKey = ProofConfirmPolicy.STANDARD.ChallengeExportKey(challengeKey),
                Theorem = "t",
                Solution = solution,
                Challenge = challenge.Clone()
            });
        }

        return entries;
    }

    private static ProofExportBlobData Sent(ProofNodeRig rig, string what)
    {
        var path = rig.In("sent.ndjson");
        File.WriteAllText(path, ProofNodeLeanFake.ExportText(what));
        var export = new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Exported, Path = path, Sha256 = ProofPackageCodec.HashFile(path), Bytes = new FileInfo(path).Length };
        return new ProofExportDelivery(rig.Blobs, rig.Logger).Send(export, CancellationToken.None);
    }

    #endregion
}
