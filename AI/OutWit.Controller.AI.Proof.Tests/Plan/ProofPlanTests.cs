using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// What each fan-out after the first sends, made of the ledger and the set as the activity makes it: the items that
/// have no answer, the sample, the third opinions, the challenges of what is to be confirmed, the confirmations, those
/// of either that go out once more, and in each case what does not go out.
/// </summary>
[TestFixture]
public sealed class ProofPlanTests
{
    #region Fields

    private ProofRunRig? m_rig;

    private ProofRunDrive m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        Use(null);
    }

    [TearDown]
    public void TearDown()
    {
        m_rig?.Dispose();
        m_rig = null;
    }

    #endregion

    #region Item Tests

    [Test]
    public async Task AnHonestRunChecksItsAcceptedItemsAgainAndConfirmsThemTest()
    {
        // Ten accepted items are fewer than the least the sample of the accepted takes: every one is checked again.
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(10)));

        Assert.That(ProofFanOut.ALL.Select(fanOut => m_run.Sections[fanOut].Entries), Is.EqualTo(new[] { 10, 0, 10, 0, 10, 0, 10, 0, 0 }));
        Assert.That(ProofFanOut.ALL.Skip(1).Select(fanOut => m_run.Sent[fanOut].Count), Is.EqualTo(new[] { 0, 1, 0, 1, 0, 1, 0, 0 }), "nothing to send is no package");
    }

    [Test]
    public async Task WhatHasNoAnswerGoesOutAgainTest()
    {
        m_run.Item = (fanOut, index, _) => fanOut != ProofFanOut.ITEMS ? null : index switch { 1 => "t", 2 => "m", 3 => "u", 4 => "f", 5 => "r", 6 => "b", _ => null };
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(10, refused: [8])), ProofFanOut.REPAIRS);

        Assert.That(m_run.ItemsOf(ProofFanOut.REPAIRS), Is.EqualTo(new[] { 1, 2, 3, 4 }));
        Assert.That(m_run.Sent[ProofFanOut.REPAIRS].Single().Verification, Is.EqualTo(ProofResultWords.CHECK));
    }

    [Test]
    public async Task ALostPackageGoesOutAgainWholeTest()
    {
        m_run.Lost = (fanOut, package, _) => fanOut == ProofFanOut.ITEMS && package == 1;
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(130)), ProofFanOut.REPAIRS);

        Assert.That(m_run.ItemsOf(ProofFanOut.REPAIRS), Is.EqualTo(Enumerable.Range(0, 65).Select(item => 2 * item + 1)));
    }

    [Test]
    public async Task TheSamplesAreOfTheSettledRowsTheAcceptedAndTheOthersApartTest()
    {
        // Every third item is rejected; those the repairs settled rest on two machines already. The others are accepted.
        m_run.Item = (fanOut, index, _) => index % 3 != 0 ? null : index < 30 && fanOut == ProofFanOut.ITEMS ? "t" : "r";
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(300)), ProofFanOut.RECHECKS);

        var ledger = await ProofLedger.OpenAsync(m_run.Run, Rig.Blobs);
        var eligible = Enumerable.Range(0, 300).Where(index => index % 3 == 0 && index >= 30).ToList();
        var accepted = Enumerable.Range(0, 300).Where(index => index % 3 != 0).ToList();
        var sampled = ProofSample.Rechecked(ledger.Data.Seed, eligible, ProofCheckOptionsRules.DEFAULT_RECHECK_RATE);
        var sampledAccepted = ProofSample.RecheckedAccepted(ledger.Data.Seed, accepted, ProofCheckOptionsRules.DEFAULT_RECHECK_RATE);
        Assert.Multiple(() =>
        {
            Assert.That(m_run.ItemsOf(ProofFanOut.REPAIRS), Is.EqualTo(Enumerable.Range(0, 10).Select(item => 3 * item)));
            Assert.That((sampled.Count, sampledAccepted.Count), Is.EqualTo((ProofSample.LEAST_RECHECKS, ProofSample.LEAST_RECHECKS)), "each sample takes its least");
            Assert.That(m_run.ItemsOf(ProofFanOut.RECHECKS), Is.EqualTo(sampled.Concat(sampledAccepted).Order()), "a reader makes them again from the seed");
        });
    }

    [Test]
    public async Task AnAcceptedItemWhoseExportAnotherSharesIsCheckedAgainTest()
    {
        // No sample: items 1 and 5 return one export for two texts, items 7 and 8 one export for one text under one challenge.
        Use(new ProofCheckOptionsData { RecheckRate = 0 });
        m_run.Item = (fanOut, index, _) => fanOut != ProofFanOut.ITEMS ? null : index switch { 5 => "a1", 8 => "a7", _ => null };
        var lines = Enumerable.Range(0, 10).Select(index => index == 8 ? 7 : index).Select((text, index) => ProofItemSets.Line($"i{index}", "", $"theorem t{text} : True := by sorry", $"by trivial{text}"));
        await m_run.RunAsync(await m_run.SetAsync(lines), ProofFanOut.DISPUTES);

        Assert.Multiple(() =>
        {
            Assert.That(m_run.ItemsOf(ProofFanOut.RECHECKS), Is.EqualTo(new[] { 1, 5 }), "one text under one challenge makes one export: of those nothing is checked");
            Assert.That(m_run.ItemsOf(ProofFanOut.DISPUTES), Is.EqualTo(Enumerable.Range(0, 10).Where(index => index != 1)),
                "two machines made another export of item 5's text, which is a lie: the rest of its package goes with it");
        });
    }

    [Test]
    public async Task OneSolutionUnderAnotherChallengeKeyIsAnotherTextTest()
    {
        // Items 0 and 1 have one challenge and one solution, but item 1 opens another namespace: one may fail where the
        // other succeeds, and the machine that answered item 1 on its own returned item 0's export for it.
        Use(new ProofCheckOptionsData { RecheckRate = 0 });
        m_run.Item = (fanOut, index, _) => fanOut == ProofFanOut.ITEMS && index == 1 ? "a0" : null;
        var lines = Enumerable.Range(0, 4).Select(index => ProofItemSets.Line($"i{index}", index == 1 ? ",\"open\":[\"Nat\"]" : "", $"theorem t{(index <= 1 ? 0 : index)} : True := by sorry", "by trivial"));
        await m_run.RunAsync(await m_run.SetAsync(lines), ProofFanOut.RECHECKS);

        Assert.That(m_run.ItemsOf(ProofFanOut.RECHECKS), Is.EqualTo(new[] { 0, 1 }));
    }

    [Test]
    public async Task NoExportIsSharedWithoutAnotherItemTest()
    {
        Use(new ProofCheckOptionsData { RecheckRate = 0 });
        var lines = Enumerable.Range(0, 10).Select(index => ProofItemSets.Line($"i{index}", "", $"theorem t{index} : True := by sorry", $"by trivial{index}"));
        await m_run.RunAsync(await m_run.SetAsync(lines), ProofFanOut.RECHECKS);

        Assert.That(m_run.Sent[ProofFanOut.RECHECKS], Is.Empty);
    }

    [Test]
    public async Task TheOtherItemsOfAPackageInWhichAReCheckFoundALieGoToThreeTest()
    {
        // Item 5's machine returned item 1's export for it, which two machines that check it again reject.
        Use(new ProofCheckOptionsData { RecheckRate = 0 });
        m_run.Item = (fanOut, index, _) => index != 5 ? null : fanOut == ProofFanOut.ITEMS ? "a1" : fanOut == ProofFanOut.RECHECKS ? "r" : null;
        var lines = Enumerable.Range(0, 300).Select(index => ProofItemSets.Line($"i{index}", "", $"theorem t{index} : True := by sorry", $"by trivial{index}"));
        await m_run.RunAsync(await m_run.SetAsync(lines), ProofFanOut.DISPUTES);

        var package = m_run.Entries<ProofItemData>(ProofFanOut.ITEMS).Single(entries => entries.Exists(item => item.Index == 5)).Select(item => item.Index).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(package, Has.Count.GreaterThan(2).And.Count.LessThan(300), "one package of several");
            Assert.That(m_run.ItemsOf(ProofFanOut.RECHECKS), Is.EqualTo(new[] { 1, 5 }));
            Assert.That(m_run.ItemsOf(ProofFanOut.DISPUTES), Is.EqualTo(package.Where(index => index != 1)), "every item of its package on that machine's word, and none of another package");
        });
    }

    [Test]
    public async Task WithoutARateNothingIsCheckedAgainTest()
    {
        Use(new ProofCheckOptionsData { RecheckRate = 0 });
        m_run.Item = (_, _, _) => "r";
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(20)), ProofFanOut.RECHECKS);

        Assert.That(m_run.Sent[ProofFanOut.RECHECKS], Is.Empty);
    }

    [Test]
    public async Task WhatTwoMachinesDidNotSettleGoesToThreeTest()
    {
        // What the two machines of a re-check say of the rejected item, by its number.
        string[] answers = ["r r", "r i", "a2 a2", "r t", "t t", "b b", "i i"];
        m_run.Item = (fanOut, index, copy) => fanOut == ProofFanOut.RECHECKS ? answers[index].Split(' ')[copy] : "r";
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(7)), ProofFanOut.DISPUTES);

        Assert.That(m_run.ItemsOf(ProofFanOut.DISPUTES), Is.EqualTo(new[] { 1, 2, 3, 4 }), "two machines that say the same settle the row, whatever the first said, unless they accept it");
    }

    #endregion

    #region Confirmation Tests

    [Test]
    public async Task OneExportOfOneChallengeIsConfirmedOnceTest()
    {
        // Three attempts at each of two theorems; two attempts at the first are the same proof.
        m_run.Item = (_, index, _) => index switch { 0 or 1 => "a1", 2 => "r", 3 => "a3", _ => "a4" };
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(6, attempts: 3)));

        var challenges = m_run.Entries<ProofChallengeEntryData>(ProofFanOut.CHALLENGES).Single();
        var asked = m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single();
        var policy = ProofConfirmPolicy.Of(Rig.Options.PermittedAxioms, false);
        Assert.Multiple(() =>
        {
            Assert.That(challenges.Select(entry => entry.Challenge), Is.EqualTo(new[] { "theorem t0 : True := by sorry", "theorem t1 : True := by sorry" }));
            Assert.That(asked.Select(entry => (entry.Index, entry.Theorem, entry.ChallengeKey, entry.Solution.Sha256)), Is.EqualTo(new[]
            {
                (0, "t0", challenges[0].Key, ProofRunRows.Digest("export 1")),
                (1, "t1", challenges[1].Key, ProofRunRows.Digest("export 3")),
                (2, "t1", challenges[1].Key, ProofRunRows.Digest("export 4"))
            }));
            Assert.That(asked.Select(entry => entry.Challenge.Sha256), Is.EqualTo(asked.Select(entry => ProofRunRows.Digest($"challenge  of {entry.ChallengeKey}"))), "the export the machines agreed on");
            Assert.That(asked.Select(entry => entry.Key), Is.EqualTo(asked.Select(entry => policy.ConfirmationKey(entry.ChallengeKey, entry.Solution.Sha256))));
            Assert.That(asked[1].Challenge.BlobId, Is.EqualTo(asked[2].Challenge.BlobId), "a machine fetches the challenge once");
        });
    }

    [Test]
    public async Task AChallengeNobodySolvedIsNotExportedTest()
    {
        m_run.Item = (_, index, _) => index == 4 ? null : "r";
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(6)), ProofFanOut.CHALLENGES);

        Assert.That(m_run.Entries<ProofChallengeEntryData>(ProofFanOut.CHALLENGES).Single().Single().Challenge, Is.EqualTo("theorem t4 : True := by sorry"));
    }

    [Test]
    public async Task ANativeRowAndOneWithoutAnExportAreSentNowhereTest()
    {
        Use(new ProofCheckOptionsData { AllowNative = true });
        m_run.Item = (_, index, _) => index switch { 0 => "n1", 1 => "a-", _ => null };
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(3)));

        Assert.Multiple(() =>
        {
            Assert.That(m_run.Entries<ProofChallengeEntryData>(ProofFanOut.CHALLENGES).Single().Single().Challenge, Is.EqualTo("theorem t2 : True := by sorry"));
            Assert.That(m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single().Single().Theorem, Is.EqualTo("t2"));
        });
    }

    [Test]
    public async Task AnAcceptanceTheReChecksFoundIsConfirmedLikeAnyOtherTest()
    {
        m_run.Item = (fanOut, _, _) => fanOut == ProofFanOut.ITEMS ? "r" : "a7";
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(1)));

        Assert.Multiple(() =>
        {
            Assert.That(m_run.ItemsOf(ProofFanOut.DISPUTES), Is.EqualTo(new[] { 0 }), "two machines accept what the first did not: three more are asked");
            Assert.That(m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single().Single().Solution.Sha256, Is.EqualTo(ProofRunRows.Digest("export 7")));
        });
    }

    [Test]
    public async Task AChallengeWithoutAnAgreedExportConfirmsNothingTest()
    {
        // In either round another one of every machine for the first challenge, and one alone for the second; two equal of the second round's three for the third.
        m_run.Challenge = (_, entry, copy) => entry.Index switch { 0 => $"e{copy}", 1 when copy > 0 => "t", 2 when copy == 0 => "e bad", _ => null };
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(3)));

        Assert.That(m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single().Select(entry => entry.Theorem), Is.EqualTo(new[] { "t2" }));
    }

    [Test]
    public async Task WhatTwoExportersDidNotSettleGoesToThreeTest()
    {
        // What the two machines say of each challenge, by its number; the last one's items are all rejected. The three of the second round are honest.
        string?[][] answers = [[null, null], [null, "e bad"], ["t", null], ["e-", null], ["c", "c"], ["e bad", "e bad"], ["t", "t"], [null, null]];
        m_run.Item = (_, index, _) => index == 7 ? "r" : null;
        m_run.Challenge = (fanOut, entry, copy) => fanOut == ProofFanOut.CHALLENGES ? answers[entry.Index][copy] : null;
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(8)));

        var first = m_run.Entries<ProofChallengeEntryData>(ProofFanOut.CHALLENGES).Single();
        var again = m_run.Entries<ProofChallengeEntryData>(ProofFanOut.RECHALLENGES).Single();
        var asked = m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single();
        Assert.Multiple(() =>
        {
            Assert.That(first, Has.Count.EqualTo(7));
            Assert.That(again.Select(entry => entry.Index), Is.EqualTo(new[] { 1, 2, 3, 6 }), "two equal answers have settled it, an error two machines find or a digest alike");
            Assert.That(again.Select(entry => (entry.Key, entry.Challenge)), Is.EqualTo(again.Select(entry => (first[entry.Index].Key, first[entry.Index].Challenge))), "each as it was sent first");
            Assert.That(asked.Select(entry => entry.Theorem), Is.EqualTo(new[] { "t0", "t1", "t2", "t3", "t5", "t6" }));
            Assert.That(asked.Where(entry => entry.Theorem != "t5").Select(entry => entry.Challenge.Sha256), Is.EqualTo(asked.Where(entry => entry.Theorem != "t5").Select(entry => ProofRunRows.Digest($"challenge  of {entry.ChallengeKey}"))), "the honest export");
        });
    }

    [Test]
    public async Task MoreExportsThanWereAskedForAreAskedForAgainTest()
    {
        // Three answers for a package of two copies, all alike: which of them is a machine's second cannot be told.
        m_run.More = (fanOut, _) => fanOut == ProofFanOut.CHALLENGES ? 1 : 0;
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(3)));
        Assert.That(m_run.Sections[ProofFanOut.RECHALLENGES].Entries, Is.EqualTo(3));
        Assert.That(m_run.Sections[ProofFanOut.CONFIRMATIONS].Entries, Is.EqualTo(3), "three more machines settled them");

        // And more again in the round that settles it: none of them counts.
        Use(null);
        m_run.More = (fanOut, _) => fanOut == ProofFanOut.CHALLENGES || fanOut == ProofFanOut.RECHALLENGES ? 1 : 0;
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(3)));
        Assert.That(m_run.Sections[ProofFanOut.RECHALLENGES].Rows, Is.Zero);
        Assert.That(m_run.Sections[ProofFanOut.CONFIRMATIONS].Entries, Is.Zero, "no round follows it");
    }

    [Test]
    public async Task ASampleOfTheAcceptedRowsIsConfirmedTest()
    {
        Use(new ProofCheckOptionsData { Confirm = ProofConfirm.Sample, ConfirmRate = 0.25 });
        m_run.Item = (_, index, _) => index % 2 == 0 ? null : "r";
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(80)));

        var ledger = await ProofLedger.OpenAsync(m_run.Run, Rig.Blobs);
        var sampled = ProofSample.Confirmed(ledger.Data.Seed, [.. Enumerable.Range(0, 40).Select(item => 2 * item)], 0.25);
        Assert.Multiple(() =>
        {
            Assert.That(sampled, Has.Count.EqualTo(10));
            Assert.That(m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single().Select(entry => entry.Theorem), Is.EqualTo(sampled.Select(index => $"t{index}")));
            Assert.That(m_run.Sections[ProofFanOut.CHALLENGES].Entries, Is.EqualTo(10), "the challenges of the sample alone");
        });
    }

    [Test]
    public async Task WhatTwoConfirmersDidNotSettleGoesToThreeTest()
    {
        m_run.Confirm = (fanOut, entry, copy) => fanOut != ProofFanOut.CONFIRMATIONS ? null : (entry.Theorem, copy) switch { ("t1", 1) => "s", ("t2", 1) => "t", ("t3", _) => "k", _ => null };
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(5)));

        var first = m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single();
        var again = m_run.Entries<ProofConfirmEntryData>(ProofFanOut.RECONFIRMATIONS).Single();
        Assert.Multiple(() =>
        {
            Assert.That(again.Select(entry => (entry.Index, entry.Theorem)), Is.EqualTo(new[] { (0, "t1"), (1, "t2") }), "two that refuse alike have settled it");
            Assert.That(again.Select(entry => (entry.Key, entry.Solution.BlobId, entry.Challenge.BlobId)), Is.EqualTo(first.Skip(1).Take(2).Select(entry => (entry.Key, entry.Solution.BlobId, entry.Challenge.BlobId))));
        });
    }

    [Test]
    public async Task ABlobThatCouldNotBeTakenIsReplacedByAnotherOfTheSameExportTest()
    {
        // Two rows returned the same export: the first one's blob is not what its record states.
        m_run.Item = (_, _, _) => "a1";
        m_run.Confirm = (fanOut, _, _) => fanOut == ProofFanOut.CONFIRMATIONS ? "d" : null;
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(2, attempts: 2)));

        var first = m_run.Entries<ProofConfirmEntryData>(ProofFanOut.CONFIRMATIONS).Single().Single();
        var again = m_run.Entries<ProofConfirmEntryData>(ProofFanOut.RECONFIRMATIONS).Single();
        Assert.Multiple(() =>
        {
            Assert.That(again.Select(entry => entry.Key), Is.All.EqualTo(first.Key));
            Assert.That(again.Select(entry => (entry.Solution.Sha256, entry.Challenge.Sha256)), Is.All.EqualTo((first.Solution.Sha256, first.Challenge.Sha256)));
            Assert.That((again[0].Solution.BlobId != first.Solution.BlobId, again[0].Challenge.BlobId != first.Challenge.BlobId), Is.EqualTo((true, true)), "neither of the two that were not taken comes first");

            // One machine can have returned one of the item's blobs and one of the challenge's, whichever those are: a pair without either was asked.
            var pairs = again.Append(first).Select(entry => (Solution: entry.Solution.BlobId, Challenge: entry.Challenge.BlobId)).ToList();
            Assert.That(pairs, Is.Unique);
            foreach (var solution in pairs.Select(pair => pair.Solution).Distinct())
            {
                foreach (var challenge in pairs.Select(pair => pair.Challenge).Distinct())
                    Assert.That(pairs.Any(pair => pair.Solution != solution && pair.Challenge != challenge), Is.True, "with both of these broken");
            }
        });
    }

    [Test]
    public async Task APackageOfConfirmationsHoldsWhatTheirCopiesAskTest()
    {
        // A hundred and fifty of two copies: packages of nine, as their copied cut's largest, and the rest.
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(150)));
        Assert.That(m_run.Sent[ProofFanOut.CONFIRMATIONS].Select(package => package.EntryCount), Is.EqualTo(Enumerable.Repeat(9, 16).Append(6)));
    }

    #endregion

    #region Order Tests

    [Test]
    public async Task APlanMadeAgainIsTheSameEntriesTest()
    {
        // Something to send in every fan-out.
        m_run.Item = (fanOut, index, copy) => index % 4 == 0 ? null : fanOut == ProofFanOut.ITEMS ? index % 4 == 1 ? "t" : "r" : fanOut == ProofFanOut.RECHECKS && copy == 1 ? "i" : "r";
        m_run.Challenge = (fanOut, entry, copy) => fanOut == ProofFanOut.CHALLENGES && copy == 1 && entry.Index % 3 == 0 ? "e bad" : null;
        m_run.Confirm = (fanOut, entry, copy) => fanOut != ProofFanOut.CONFIRMATIONS ? null : entry.Theorem == "t8" ? "j" : copy == 1 ? "s" : null;
        var items = await m_run.SetAsync(ProofRunDrive.Lines(200));
        foreach (var fanOut in ProofPlan.PLANNED)
        {
            var before = await m_run.RunAsync(items, ProofFanOut.ALL[fanOut.Place - 1]);
            var one = await ProofPlan.RunAsync(before, fanOut, Rig.Call);
            var two = await ProofPlan.RunAsync(before, fanOut, Rig.Call);

            Assert.That(one, Is.Not.Empty, fanOut.Word);
            Assert.That(two.Select(package => package.IndexDigest), Is.EqualTo(one.Select(package => package.IndexDigest)), fanOut.Word);
            Assert.That(two.Select(package => package.Ticket).Intersect(one.Select(package => package.Ticket)), Is.Empty, "under tickets of their own");
            Assert.That(two.Select(package => package.EntriesSha256), Is.EqualTo(one.Select(package => package.EntriesSha256)), fanOut.Word);
        }
    }

    [Test]
    public async Task AFanOutOutOfItsOrderIsTheScriptsFaultTest()
    {
        var run = await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(3)), ProofFanOut.ITEMS);

        Assert.ThrowsAsync<InvalidOperationException>(() => ProofPlan.RunAsync(run, ProofFanOut.DISPUTES, Rig.Call));
        Assert.DoesNotThrowAsync(() => ProofPlan.RunAsync(run, ProofFanOut.REPAIRS, Rig.Call));
    }

    [Test]
    public async Task ALedgerOfAnotherSetIsRefusedTest()
    {
        m_run.Item = (_, _, _) => "t";
        var run = await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(5)), ProofFanOut.ITEMS);
        var ledger = await ProofLedger.OpenAsync(run, Rig.Blobs);
        ledger.Data.ItemsBlobId = await m_run.SetAsync(ProofRunDrive.Lines(4));
        var other = await ledger.StoreAsync(Rig.Folder);
        var files = Directory.GetFiles(Rig.Folder);

        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => ProofPlan.RunAsync(other, ProofFanOut.REPAIRS, Rig.Call))!;
        Assert.That(failure.Message, Does.Contain("not made from this item set"));
        Assert.That(Directory.GetFiles(Rig.Folder), Is.EqualTo(files), "no working file is left");
    }

    [Test]
    public async Task ACancelledJobEndsAPlanTest()
    {
        m_run.Item = (_, _, _) => "t";
        var run = await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(5)), ProofFanOut.ITEMS);

        var files = Directory.GetFiles(Rig.Folder);
        Rig.Cancellation = new CancellationToken(true);
        Assert.CatchAsync<OperationCanceledException>(() => ProofPlan.RunAsync(run, ProofFanOut.REPAIRS, Rig.Call));
        Assert.That(Directory.GetFiles(Rig.Folder), Is.EqualTo(files));
    }

    #endregion

    #region Tools

    private void Use(ProofCheckOptionsData? options)
    {
        TearDown();
        m_rig = new ProofRunRig(options);
        m_run = new ProofRunDrive(m_rig);
    }

    #endregion

    #region Properties

    private ProofRunRig Rig => m_rig!;

    #endregion
}
