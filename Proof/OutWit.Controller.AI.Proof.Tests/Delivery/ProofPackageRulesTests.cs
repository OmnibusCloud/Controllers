using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Delivery;

/// <summary>
/// What a node holds a package's reference to before it fetches anything: each rule with its refusal, and the
/// honest references that still pass. A refusal's words carry nothing of the reference but a cut version.
/// </summary>
[TestFixture]
public sealed class ProofPackageRulesTests
{
    #region Constants

    private static readonly string[] CHECKS = [ProofResultWords.CHECK, ProofResultWords.RECHECK];

    private static readonly Guid EXPORT = Guid.NewGuid();

    private static readonly (string Name, Action<ProofBatchData> Break, string Code)[] BROKEN =
    [
        ("another version", package => package.RequiredControllerVersion = "0.1.0", ProofResultWords.VERSION_MISMATCH),
        ("no version", package => package.RequiredControllerVersion = "", ProofResultWords.VERSION_MISMATCH),
        ("null version", package => package.RequiredControllerVersion = null!, ProofResultWords.VERSION_MISMATCH),
        ("another verification", package => package.Verification = ProofResultWords.CONFIRM, ProofResultWords.PACKAGE_INVALID),
        ("no verification", package => package.Verification = null!, ProofResultWords.PACKAGE_INVALID),
        ("no ticket", package => package.Ticket = "", ProofResultWords.TICKET_INVALID),
        ("null ticket", package => package.Ticket = null!, ProofResultWords.TICKET_INVALID),
        ("a short ticket", package => package.Ticket = package.Ticket[1..], ProofResultWords.TICKET_INVALID),
        ("a ticket of other characters", package => package.Ticket = package.Ticket[1..] + "G", ProofResultWords.TICKET_INVALID),
        ("no blob", package => package.EntriesBlobId = Guid.Empty, ProofResultWords.PACKAGE_INVALID),
        ("no size", package => package.EntriesBytes = 0, ProofResultWords.PACKAGE_INVALID),
        ("a size below nothing", package => package.EntriesBytes = -1, ProofResultWords.PACKAGE_INVALID),
        ("no digest", package => package.EntriesSha256 = "", ProofResultWords.PACKAGE_INVALID),
        ("a digest in capitals", package => package.EntriesSha256 = package.EntriesSha256.ToUpperInvariant(), ProofResultWords.PACKAGE_INVALID),
        ("no digest of its entries", package => package.IndexDigest = null!, ProofResultWords.PACKAGE_INVALID),
        ("no entries", package => package.EntryCount = 0, ProofResultWords.PACKAGE_INVALID),
        ("more entries than a package may have", package => package.EntryCount = ProofPackageCodec.MAX_ENTRIES + 1, ProofResultWords.PACKAGE_TOO_LARGE),
        ("more bytes than a package may have", package => package.EntriesBytes = ProofPackageCodec.MAX_ENTRIES_BLOB_BYTES + 1, ProofResultWords.PACKAGE_TOO_LARGE),
        ("an export twice", package => package.ExportBlobIds = [EXPORT, EXPORT], ProofResultWords.PACKAGE_INVALID),
        ("an export without its blob", package => package.ExportBlobIds = [EXPORT, Guid.Empty], ProofResultWords.PACKAGE_INVALID),
        ("more exports than its entries can need", package => package.ExportBlobIds = Exports(7), ProofResultWords.PACKAGE_INVALID),
        ("no options", package => package.Options = null, ProofResultWords.PACKAGE_INVALID),
        ("a budget out of its range", package => package.Options!.MaxHeartbeats = ProofCheckOptionsRules.MAX_HEARTBEATS + 1, ProofResultWords.PACKAGE_INVALID),
        ("a cap below nothing", package => package.Options!.HardCapSeconds = -1, ProofResultWords.PACKAGE_INVALID),
        ("an axiom without a name", package => package.Options!.PermittedAxioms = [""], ProofResultWords.PACKAGE_INVALID),
        ("another profile", package => package.ProfileManifestSha256 = new string('0', 64), ProofResultWords.PROFILE_UNAVAILABLE),
        ("no profile", package => package.ProfileManifestSha256 = null!, ProofResultWords.PROFILE_UNAVAILABLE)
    ];

    #endregion

    #region Refusal Tests

    [TestCaseSource(nameof(Broken))]
    public void APackageThatIsNotInFormIsRefusedTest(string name)
    {
        var (_, spoil, code) = BROKEN.Single(one => one.Name == name);
        var package = Honest();
        spoil(package);

        var refused = Assert.Throws<ProofPackageException>(() => ProofPackageRules.EnsureAcceptable(package, CHECKS))!;
        Assert.That(refused.Code, Is.EqualTo(code), refused.Message);
    }

    [Test]
    public void AVersionIsShownCutAndWithoutOtherCharactersTest()
    {
        var package = Honest();
        package.RequiredControllerVersion = "1.0.0-x<script>\n" + new string('9', 1000);

        var refused = Assert.Throws<ProofPackageException>(() => ProofPackageRules.EnsureAcceptable(package, CHECKS))!;
        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("1.0.0-x?script??999"));
            Assert.That(refused.Message, Has.Length.LessThan(150));
        });
    }

    #endregion

    #region Honest Tests

    [Test]
    public void AnHonestPackagePassesTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(), CHECKS), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.Verification = ProofResultWords.RECHECK), CHECKS), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.EntryCount = ProofPackageCodec.MAX_ENTRIES), CHECKS), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.EntriesBytes = ProofPackageCodec.MAX_ENTRIES_BLOB_BYTES), CHECKS), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.Options = new ProofCheckOptionsData { PermittedAxioms = [], AllowNative = true }), CHECKS), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.ProfileId = "a label"), CHECKS), Throws.Nothing, "the id is a label for people");
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.ExportBlobIds = []), CHECKS), Throws.Nothing, "none, in its other form");
            Assert.That(() => ProofPackageRules.EnsureAcceptable(Honest(package => package.ExportBlobIds = Exports(6)), CHECKS), Throws.Nothing, "two for each of three entries");
        });
    }

    #endregion

    #region Export Tests

    [Test]
    public void AnEntrysExportsAreAmongTheNamedOnesTest()
    {
        ProofConfirmEntryData[] entries = [Confirmation(0), Confirmation(1)];
        var needed = ProofExportNames.Needed(entries)!;
        Assert.That(needed, Is.EqualTo(new[] { entries[0].Solution.BlobId, entries[0].Challenge.BlobId, entries[1].Solution.BlobId, entries[1].Challenge.BlobId }));

        Assert.Multiple(() =>
        {
            Assert.That(() => ProofPackageRules.EnsureNamed(Honest(package => package.ExportBlobIds = needed), entries), Throws.Nothing);
            Assert.That(() => ProofPackageRules.EnsureNamed(Honest(package => package.ExportBlobIds = [.. needed.AsEnumerable().Reverse(), EXPORT]), entries), Throws.Nothing, "in any order, and more than are needed");
            Assert.That(() => ProofPackageRules.EnsureNamed(Honest(), new[] { new ProofItemData() }), Throws.Nothing, "an item needs no export");
            Assert.That(() => ProofPackageRules.EnsureNamed(Honest(), new[] { new ProofChallengeEntryData() }), Throws.Nothing, "nor does a challenge");
            foreach (var named in new[] { null, [], needed[1..], needed[..^1], [.. needed[1..], EXPORT] })
            {
                var refused = Assert.Throws<ProofPackageException>(() => ProofPackageRules.EnsureNamed(Honest(package => package.ExportBlobIds = named), entries))!;
                Assert.That(refused.Code, Is.EqualTo(ProofResultWords.PACKAGE_INVALID));
                Assert.That(needed.Where(blob => refused.Message.Contains(blob.ToString("N")[..8], StringComparison.OrdinalIgnoreCase)), Is.Empty, "the words carry no blob");
            }
        });
    }

    #endregion

    #region Tools

    private static IEnumerable<string> Broken()
    {
        return BROKEN.Select(one => one.Name);
    }

    private static List<Guid> Exports(int count)
    {
        return [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];
    }

    private static ProofConfirmEntryData Confirmation(int index)
    {
        return new ProofConfirmEntryData { Index = index, Solution = ProofRunRows.Export($"item {index}"), Challenge = ProofRunRows.Export($"challenge t{index}") };
    }

    private static ProofBatchData Honest(Action<ProofBatchData>? change = null)
    {
        var package = new ProofBatchData
        {
            Verification = ProofResultWords.CHECK,
            EntriesBlobId = Guid.NewGuid(),
            EntriesSha256 = new string('a', 64),
            EntriesBytes = 1000,
            EntryCount = 3,
            IndexDigest = ProofTickets.IndexDigest([0, 1, 2]),
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            ProfileId = ProofProfilePins.ID,
            ProfileManifestSha256 = ProofProfilePins.MANIFEST_SHA256,
            Options = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData())
        };
        change?.Invoke(package);
        return package;
    }

    #endregion
}
