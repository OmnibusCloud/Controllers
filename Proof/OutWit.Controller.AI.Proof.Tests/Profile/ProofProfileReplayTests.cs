using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Documents;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A replay profile as a node takes it from its document, every rule a fetch depends on with its refusal, and the parts
/// a node prepares for a project's compiled form: the check profile's own when the revision is its, the revision's
/// release and compiled files when it is not.
/// </summary>
[TestFixture]
public sealed class ProofProfileReplayTests
{
    #region Constants

    private const string PLATFORM = ProofProfilePlatforms.LINUX_X64;
    private const string OTHER_MATHLIB = "0123456789abcdef0123456789abcdef01234567";

    /// <summary>The digest of another revision's environment than the check profile's.</summary>
    private static readonly string OTHER_TREE = new('9', 64);

    #endregion

    #region Document Tests

    [Test]
    public void AnHonestDocumentIsTakenTest()
    {
        var document = ProofDocumentSamples.CheckProfile();

        var replay = ProofProfileReplay.Of(document, PLATFORM, out var problem);

        Assert.Multiple(() =>
        {
            Assert.That(problem, Is.Null);
            Assert.That((replay!.Version, replay.Githash, replay.Mathlib), Is.EqualTo((ProofDocumentSamples.LEAN, ProofDocumentSamples.LEAN_GITHASH, ProofDocumentSamples.MATHLIB)));
            Assert.That(replay.Archive.Sha256, Is.EqualTo(ProofDocumentSamples.LEAN_LINUX_SHA256), "the archive of this platform");
            Assert.That(replay.Packed.Select(file => file.Url), Is.EqualTo(document.Cache.Ltar.Select(file => file.Key)));
            Assert.That(replay.AddressOf("13377230713216412393"), Is.EqualTo("https://cache.mathlib.org/mathlib4/f/13377230713216412393.ltar"));
            Assert.That(replay.ManifestSha256, Is.EqualTo(document.Environment.ManifestSha256));
        });
    }

    [TestCase("a Lean version not in the form of one")]
    [TestCase("a build that is no commit")]
    [TestCase("a revision that is no commit")]
    [TestCase("no archive for the platform")]
    [TestCase("two archives for the platform")]
    [TestCase("an archive from another host")]
    [TestCase("an archive of another release")]
    [TestCase("an archive without a digest")]
    [TestCase("an archive of no bytes")]
    [TestCase("packed files from another cache")]
    [TestCase("a container that is no plain name")]
    [TestCase("no packed files")]
    [TestCase("a key that is no key")]
    [TestCase("a key twice")]
    [TestCase("a packed file of no bytes")]
    [TestCase("packed files past the bytes of a profile")]
    [TestCase("no manifest")]
    public void ADocumentAFetchCannotDependOnIsRefusedTest(string broken)
    {
        var document = ProofDocumentSamples.CheckProfile();
        var archive = document.Lean.Archives.Single(one => one.Platform == PLATFORM);
        switch (broken)
        {
            case "a Lean version not in the form of one": document.Lean.Version = "4.36"; break;
            case "a build that is no commit": document.Lean.Githash = "main"; break;
            case "a revision that is no commit": document.Mathlib.Commit = "v4.36.0"; break;
            case "no archive for the platform": document.Lean.Archives.Remove(archive); break;
            case "two archives for the platform": document.Lean.Archives.Add((ProofProfileArchiveData)archive.Clone()); break;
            case "an archive from another host": archive.Url = archive.Url.Replace("github.com", "example.com", StringComparison.Ordinal); break;
            case "an archive of another release": archive.Url = archive.Url.Replace("/v4.36.0/", "/v4.35.0/", StringComparison.Ordinal); break;
            case "an archive without a digest": archive.Sha256 = ""; break;
            case "an archive of no bytes": archive.Bytes = 0; break;
            case "packed files from another cache": document.Cache.Endpoint = "https://cache.example.com"; break;
            case "a container that is no plain name": document.Cache.Container = "../mathlib4"; break;
            case "no packed files": document.Cache.Ltar.Clear(); break;
            case "a key that is no key": document.Cache.Ltar[0].Key = "../../etc"; break;
            case "a key twice": document.Cache.Ltar[1].Key = document.Cache.Ltar[0].Key; break;
            case "a packed file of no bytes": document.Cache.Ltar[0].Bytes = 0; break;
            case "packed files past the bytes of a profile": document.Cache.Ltar[0].Bytes = ProofProfileReplay.MOST_BYTES; break;
            default: document.Environment.ManifestSha256 = "none"; break;
        }

        var replay = ProofProfileReplay.Of(document, PLATFORM, out var problem);

        Assert.Multiple(() =>
        {
            Assert.That(replay, Is.Null);
            Assert.That(problem, Is.Not.Null.And.Not.Empty);
            Assert.That(problem, Does.Not.Contain("example.com").And.Not.Contain("../"), "a refusal does not repeat the document");
        });
    }

    [Test]
    public void PackedFilesFromAnotherPlaceAreTakenWhereTheNodeIsToldSoTest()
    {
        var document = ProofDocumentSamples.CheckProfile();
        document.Cache.Endpoint = "http://127.0.0.1:5000";

        var replay = ProofProfileReplay.Of(document, PLATFORM, out var problem, new ProofProfileOrigins(["127.0.0.1"]));

        Assert.That((replay?.Endpoint, problem), Is.EqualTo(("http://127.0.0.1:5000/mathlib4/f/", (string?)null)));
    }

    #endregion

    #region Parts Tests

    [Test]
    public void TheCheckProfilesRevisionTakesTheCheckProfilesPartsTest()
    {
        var set = Set();

        var parts = set.With(Replay(set.Toolchain.Archive.Sha256, set.Library.Tree.Sha256)).Parts(ProofProfileUse.Compiled);

        Assert.Multiple(() =>
        {
            Assert.That(parts.Select(part => part.Kind), Is.EqualTo(new[] { ProofProfilePartKind.Toolchain, ProofProfilePartKind.StatementCheck, ProofProfilePartKind.Library }));
            Assert.That(set.Parts(ProofProfileUse.Compiled).Select(part => part.Kind), Is.EqualTo(parts.Select(part => part.Kind)), "as without a replay profile");
        });
    }

    [Test]
    public void ARevisionOfTheSameLeanTakesItsCompiledFilesOnTheCheckToolchainTest()
    {
        var set = Set();

        var parts = set.With(Replay(set.Toolchain.Archive.Sha256, OTHER_TREE)).Parts(ProofProfileUse.Compiled);

        Assert.Multiple(() =>
        {
            Assert.That(parts.Select(part => part.Kind), Is.EqualTo(new[] { ProofProfilePartKind.Toolchain, ProofProfilePartKind.StatementCheck, ProofProfilePartKind.Cache }));
            Assert.That(parts[2].MadeWith, Is.EqualTo(ProofProfilePartKind.Toolchain));
        });
    }

    [Test]
    public void ARevisionOfAnotherLeanTakesItsReleaseAndItsCompiledFilesTest()
    {
        var set = Set();
        var replayed = set.With(Replay(ProofDocumentSamples.LEAN_LINUX_SHA256.Replace('2', '3'), OTHER_TREE));

        var parts = replayed.Parts(ProofProfileUse.Compiled);

        Assert.Multiple(() =>
        {
            Assert.That(parts.Select(part => part.Kind),
                Is.EqualTo(new[] { ProofProfilePartKind.Toolchain, ProofProfilePartKind.StatementCheck, ProofProfilePartKind.Release, ProofProfilePartKind.Cache }));
            Assert.That(parts[3].MadeWith, Is.EqualTo(ProofProfilePartKind.Release), "unpacked by the revision's own tool");
            Assert.That(replayed.Parts(ProofProfileUse.Make).Select(part => part.Kind), Is.EqualTo(new[] { ProofProfilePartKind.Release }));
            Assert.That(set.Parts(ProofProfileUse.Make).Select(part => part.Kind), Is.EqualTo(new[] { ProofProfilePartKind.Toolchain }));
        });
    }

    [Test]
    public void TheCheckProfilesPartsAndItsStatementCheckAreAlwaysSparedTest()
    {
        var set = Set().With(Replay(ProofDocumentSamples.LEAN_LINUX_SHA256.Replace('2', '3'), OTHER_TREE));

        Assert.That(set.Pinned().Select(part => part.Kind), Is.EquivalentTo(set.Parts().Select(part => part.Kind).Append(ProofProfilePartKind.StatementCheck)));
    }

    #endregion

    #region Tools

    private static ProofProfileSet Set()
    {
        return ProofProfileSet.Check(PLATFORM)!;
    }

    private static ProofProfileReplay Replay(string archiveSha256, string manifestSha256)
    {
        var release = ProofProfileReplay.Release(ProofDocumentSamples.LEAN, ProofDocumentSamples.LEAN_GITHASH, OTHER_MATHLIB,
            new ProofProfileArchive { Url = "https://github.com/leanprover/lean4/releases/download/v4.36.0/lean-4.36.0-linux.tar.zst", Sha256 = archiveSha256, Bytes = 1 });
        return new ProofProfileReplay
        {
            Id = release.Id, Version = release.Version, Githash = release.Githash, Mathlib = release.Mathlib, Archive = release.Archive, Endpoint = release.Endpoint,
            Origins = release.Origins, Packed = [new ProofProfileArchive { Url = "1234", Sha256 = manifestSha256, Bytes = 1 }], ManifestSha256 = manifestSha256, Files = 1, Bytes = 1
        };
    }

    #endregion
}
