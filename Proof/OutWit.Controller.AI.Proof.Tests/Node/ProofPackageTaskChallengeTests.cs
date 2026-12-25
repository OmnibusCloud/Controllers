using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A package of challenges on a node, the toolchain's programs stood in for: each is exported once under the
/// run's axiom policy, one that does not elaborate is a row with its first error, and a package whose
/// challenges are not what their keys were made of is refused.
/// </summary>
[TestFixture]
public sealed class ProofPackageTaskChallengeTests
{
    #region Row Tests

    [Test]
    public async Task EveryChallengeHasItsExportUnderTheRunsPolicyTest()
    {
        using var rig = new ProofNodeRig();
        var entries = Entries(3);
        var package = await PackageAsync(rig, entries);
        package.Options!.PermittedAxioms = ["propext"];

        var result = await rig.ExportAsync(package);
        var rows = rig.Rows<ProofChallengeRowData>(result, ProofPackageKind.ChallengeRows);

        var policy = ProofConfirmPolicy.Of(["propext"], allowNative: false);
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Index), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(rows.Select(row => row.Key), Is.EqualTo(entries.Select(entry => entry.Key)));
            Assert.That(rows.Select(row => row.ExportKey), Is.EqualTo(entries.Select(entry => policy.ChallengeExportKey(entry.Key))), "another policy is another export");
            Assert.That(rows.Select(row => row.Ticket), Has.All.EqualTo(package.Ticket));
            Assert.That(rows.Select(row => row.Verdict), Has.All.EqualTo(ProofResultWords.ACCEPTED));
            Assert.That(rows.Select(row => row.Seconds), Has.All.EqualTo(2 * ProofNodeLeanFake.SECONDS), "the elaboration and the export");
            Assert.That(rows.Select(row => rig.ExportText(row.Export!)), Is.EqualTo(Enumerable.Range(0, 3).Select(index => ProofNodeLeanFake.ExportText($"challenge t{index}"))));
            Assert.That(rig.Lean.Challenges.Select(request => request.Policy.Set.Single()), Has.All.EqualTo("propext"));
            Assert.That(rig.Lean.Challenges.Select(request => request.Header.Imports.Single()), Has.All.EqualTo("Mathlib"));
            Assert.That(result.ExportBlobIds, Is.EqualTo(rows.Select(row => row.Export!.BlobId)));
            Assert.That(ProofTestBlobWalk.Find(result), Is.EquivalentTo(rig.Blobs.Ids.Where(blob => blob != package.EntriesBlobId)), "a server finds every blob the machine made");
            Assert.That(rig.Left, Is.EqualTo(new[] { "rows.bin" }));
            Assert.That(rig.Reports.Last().Stage, Is.EqualTo("3/3 statements exported"));
        });
    }

    [Test]
    public async Task AChallengeThatDoesNotElaborateIsARowTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Judge = index => index == 1 ? ProofNodeLeanFake.Result(ProofCheckVerdict.ChallengeError, error: "unknown identifier 'q'") : null;

        var result = await rig.ExportAsync(await PackageAsync(rig, Entries(2)));
        var rows = rig.Rows<ProofChallengeRowData>(result, ProofPackageKind.ChallengeRows);

        Assert.Multiple(() =>
        {
            Assert.That(result.ExportBlobIds, Is.EqualTo(new[] { rows[0].Export!.BlobId }), "the answer names the export there is");
            Assert.That(rows[1].Verdict, Is.EqualTo(ProofResultWords.CHALLENGE_ERROR));
            Assert.That(rows[1].Execution, Is.EqualTo(ProofResultWords.COMPLETED));
            Assert.That(rows[1].Message, Is.EqualTo("unknown identifier 'q'"));
            Assert.That(rows[1].Errors, Is.EqualTo(1));
            Assert.That(rows[1].Export, Is.Null);
            Assert.That(rows[0].Export, Is.Not.Null);
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public async Task AChallengeThatIsNotItsKeysIsRefusedBeforeTheProfileIsFetchedTest()
    {
        var other = Entries(2);
        other[1].Key = Entries(1)[0].Key;
        var opened = Entries(2);
        opened[1].Open = ["Nat"];
        var unsafeText = Entries(2);
        unsafeText[1].Challenge = "axiom t1 : False";
        var many = Entries(1);
        many[0].Open = [.. Enumerable.Repeat("Nat", 17)];

        foreach (var entries in new[] { other, opened, unsafeText, many })
            await RefusedAsync(entries, ProofResultWords.PACKAGE_MISMATCH);
    }

    [Test]
    public async Task AChallengeTwiceIsRefusedTest()
    {
        var entries = Entries(2);
        entries[1] = new ProofChallengeEntryData { Index = 1, Key = entries[0].Key, Challenge = entries[0].Challenge };

        await RefusedAsync(entries, ProofResultWords.PACKAGE_MISMATCH);
    }

    [Test]
    public async Task AChallengeWithoutATextIsRefusedTest()
    {
        var entries = Entries(1);
        entries[0].Challenge = null!;

        await RefusedAsync(entries, ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public async Task AMachineTooSmallForTheProfileFetchesNothingTest()
    {
        using var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));

        Assert.That((await rig.ExportAsync(await PackageAsync(rig, Entries(1)))).FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task WhenLeanCouldBeHadForNoneThePackageSaysWhyTest()
    {
        using var rig = new ProofNodeRig();
        rig.Lean.Judge = _ => ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, ProofCheckCause.ProfileNotLoaded);

        Assert.That((await rig.ExportAsync(await PackageAsync(rig, Entries(2)))).FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
    }

    #endregion

    #region Tools

    private static async Task RefusedAsync(IReadOnlyCollection<ProofChallengeEntryData> entries, string code)
    {
        using var rig = new ProofNodeRig();
        var result = await rig.ExportAsync(await PackageAsync(rig, entries));
        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(code), result.FaultMessage);
            Assert.That(rig.Server.Requests, Is.Empty);
        });
    }

    private static Task<ProofBatchData> PackageAsync(ProofNodeRig rig, IReadOnlyCollection<ProofChallengeEntryData> entries)
    {
        return rig.PackageAsync(ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, entries, entry => entry.Index);
    }

    private static List<ProofChallengeEntryData> Entries(int count)
    {
        return [.. ProofNodeRig.Items(count).Select(item => new ProofChallengeEntryData
        {
            Index = item.Index,
            Challenge = item.Challenge,
            Key = ProofChallengeExport.Key(ProofProfilePins.MANIFEST_SHA256, ProofLangSanitizer.Challenge(item.Challenge).Value!)
        })];
    }

    #endregion
}
