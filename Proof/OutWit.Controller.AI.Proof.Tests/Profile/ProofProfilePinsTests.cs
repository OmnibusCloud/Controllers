using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The controller's pins of the profile, held to the recipe's (<c>mathlib/pins.env</c>), which the
/// workflow holds its builds to, and to the pins the other tests fetch Lean and Mathlib by.
/// </summary>
[TestFixture]
public sealed class ProofProfilePinsTests
{
    #region Constants

    /// <summary>The SHA-256 of the source the pinned compiled module is made of.</summary>
    private const string MODULE_SOURCE = "bc42a62c86531638a22abe8a7da6354b95f701ce02f8eef1a44c1fb3843ead89";

    #endregion

    #region Fields

    private static readonly Dictionary<string, string> RECIPE = Pins("OutWit.Controller.AI.Proof.Assets", "mathlib", "pins.env");

    #endregion

    #region Tests

    [TestCase(ProofProfilePlatforms.LINUX_X64, "LINUX_X64")]
    [TestCase(ProofProfilePlatforms.WIN_X64, "WIN_X64")]
    [TestCase(ProofProfilePlatforms.OSX_ARM64, "OSX_ARM64")]
    public void AToolchainIsPinnedAsTheRecipePinsItTest(string platform, string key)
    {
        var toolchain = ProofProfilePins.Toolchain(platform)!;

        Assert.Multiple(() =>
        {
            Assert.That(toolchain.Version, Is.EqualTo(RECIPE["LEAN_VERSION"]));
            Assert.That(toolchain.Archive.Url, Is.EqualTo(RECIPE["LEAN_URL"] + "/" + RECIPE[$"LEAN_{key}_FILE"]));
            Assert.That(toolchain.Archive.Sha256, Is.EqualTo(RECIPE[$"LEAN_{key}_SHA256"]));
            Assert.That(toolchain.Archive.Bytes, Is.EqualTo(Number($"LEAN_{key}_BYTES")));
            Assert.That(toolchain.Archive.Origins, Is.SameAs(ProofProfileOrigins.GitHub));
            Assert.That(toolchain.Archive.Origins.Refusal(new Uri(toolchain.Archive.Url)), Is.Null);
            Assert.That(toolchain.Tree.Files, Is.EqualTo(Number($"LEAN_{key}_TREE_FILES")));
            Assert.That(toolchain.Tree.Bytes, Is.EqualTo(Number($"LEAN_{key}_TREE_BYTES")));
            Assert.That(toolchain.Tree.Longest, Is.EqualTo(Number($"LEAN_{key}_TREE_LONGEST")));
            Assert.That(toolchain.Tree.Sha256, Is.EqualTo(RECIPE[$"LEAN_{key}_TREE_SHA256"]));
        });
    }

    [Test]
    public void ThePortableGitIsPinnedAsTheRecipePinsItTest()
    {
        var git = ProofProfilePins.Git(ProofProfilePlatforms.WIN_X64)!;

        Assert.Multiple(() =>
        {
            Assert.That(git.Version, Is.EqualTo(RECIPE["GIT_VERSION"]).And.EqualTo(ProofProfilePins.GIT_VERSION));
            Assert.That(git.Archive.Url, Is.EqualTo(RECIPE["GIT_URL"] + "/" + RECIPE["GIT_WIN_X64_FILE"]));
            Assert.That(git.Archive.Url, Does.StartWith("https://github.com/git-for-windows/git/releases/download/"), "from its publisher's own release");
            Assert.That(git.Archive.Sha256, Is.EqualTo(RECIPE["GIT_WIN_X64_SHA256"]));
            Assert.That(git.Archive.Bytes, Is.EqualTo(Number("GIT_WIN_X64_BYTES")));
            Assert.That(git.Archive.Origins, Is.SameAs(ProofProfileOrigins.GitHub));
            Assert.That(git.Archive.Origins.Refusal(new Uri(git.Archive.Url)), Is.Null);
            Assert.That(git.Tree.Files, Is.EqualTo(Number("GIT_WIN_X64_TREE_FILES")));
            Assert.That(git.Tree.Bytes, Is.EqualTo(Number("GIT_WIN_X64_TREE_BYTES")));
            Assert.That(git.Tree.Longest, Is.EqualTo(Number("GIT_WIN_X64_TREE_LONGEST")));
            Assert.That(git.Tree.Sha256, Is.EqualTo(RECIPE["GIT_WIN_X64_TREE_SHA256"]));
            Assert.That(ProofProfileSet.Check(ProofProfilePlatforms.WIN_X64)!.Git!.Tree.Sha256, Is.EqualTo(git.Tree.Sha256));
            Assert.That(ProofProfilePins.Git(ProofProfilePlatforms.LINUX_X64), Is.Null);
            Assert.That(ProofProfilePins.Git(ProofProfilePlatforms.OSX_ARM64), Is.Null);
        });
    }

    [Test]
    public void TheLibraryIsPinnedAsTheRecipePinsItTest()
    {
        var library = ProofProfilePins.Library;

        Assert.Multiple(() =>
        {
            Assert.That(library.Archive.Url, Is.EqualTo($"https://github.com/OmnibusCloud/Controllers/releases/download/{RECIPE["ASSET_RELEASE"]}/{RECIPE["ASSET_FILE"]}"));
            Assert.That(library.Archive.Sha256, Is.EqualTo(RECIPE["ASSET_SHA256"]));
            Assert.That(library.Archive.Bytes, Is.EqualTo(Number("ASSET_BYTES")));
            Assert.That(library.Archive.Origins, Is.SameAs(ProofProfileOrigins.GitHub));
            Assert.That(library.Archive.Origins.Refusal(new Uri(library.Archive.Url)), Is.Null);
            Assert.That(library.Tree.Sha256, Is.EqualTo(RECIPE["MANIFEST_SHA256"]).And.EqualTo(ProofProfilePins.MANIFEST_SHA256));
            Assert.That(library.Tree.Files, Is.EqualTo(Number("MANIFEST_FILES")));
            Assert.That(library.Tree.Bytes, Is.EqualTo(Number("MANIFEST_BYTES")));
            Assert.That(library.Tree.Longest, Is.EqualTo(Number("MANIFEST_LONGEST")));
            Assert.That(library.Packed, Is.EqualTo(Number("LTAR_FILES")));
            Assert.That(library.UnpackedBytes, Is.EqualTo(Number("UNPACKED_BYTES")));
            Assert.That(RECIPE["ASSET_RELEASE"], Is.EqualTo(ProofProfilePins.ASSET_RELEASE));
            Assert.That(RECIPE["MANIFEST_OLEAN_SHA256"], Is.EqualTo(ProofProfilePins.MANIFEST_OLEAN_SHA256));
            Assert.That(RECIPE["MANIFEST_OLEAN_SERVER_SHA256"], Is.EqualTo(ProofProfilePins.MANIFEST_OLEAN_SERVER_SHA256));
            Assert.That(RECIPE["MANIFEST_OLEAN_PRIVATE_SHA256"], Is.EqualTo(ProofProfilePins.MANIFEST_OLEAN_PRIVATE_SHA256));
            Assert.That(RECIPE["MANIFEST_IR_SHA256"], Is.EqualTo(ProofProfilePins.MANIFEST_IR_SHA256));
        });
    }

    [Test]
    public void WhatIsUnpackedAndNotKeptFitsWhatIsAskedForTest()
    {
        // The store asks for disk and for path lengths by what it keeps; while a library is made there is more.
        const string STAGED = "staging/00000000/files/";
        const string HELD = "parts/mathlib-00000000-2/files/";

        Assert.Multiple(() =>
        {
            Assert.That(Number("UNPACKED_FILES"), Is.LessThanOrEqualTo((long)ProofProfilePartLibrary.FILES_PACKED * ProofProfilePins.Library.Packed));
            Assert.That(STAGED.Length + Number("UNPACKED_LONGEST"), Is.LessThanOrEqualTo(HELD.Length + Number("MANIFEST_LONGEST")));
        });
    }

    [Test]
    public void TheIdNamesTheVersionsOfTheProfileTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That($"lean-{RECIPE["LEAN_VERSION"]}-mathlib-{RECIPE["MATHLIB_COMMIT"][..8]}", Is.EqualTo(ProofProfilePins.ID).And.EqualTo(ProofCheckOptionsRules.DEFAULT_PROFILE));
            Assert.That(RECIPE["LEAN_VERSION"], Is.EqualTo(ProofProfilePins.LEAN_VERSION));
            Assert.That(RECIPE["LEAN_GITHASH"], Is.EqualTo(ProofProfilePins.LEAN_GITHASH));
            Assert.That(RECIPE["MATHLIB_COMMIT"], Is.EqualTo(ProofProfilePins.MATHLIB_COMMIT));
            Assert.That(RECIPE["MATHLIB_TAG"], Is.EqualTo(ProofProfilePins.MATHLIB_TAG));
            Assert.That(RECIPE["ASSET_RELEASE"], Does.Contain(RECIPE["MATHLIB_TAG"]).And.EndWith(RECIPE["MATHLIB_COMMIT"][..8]));
        });
    }

    [Test]
    public void TheOtherTestsFetchTheSameLeanAndMathlibTest()
    {
        var lean = Pins("OutWit.Controller.AI.Proof.Tests", "Lean", "Real", "pins.env");
        var exports = Pins("OutWit.Controller.AI.Proof.Tests", "Export", "Real", "pins.env");

        Assert.Multiple(() =>
        {
            Assert.That(lean["LEAN_VERSION"], Is.EqualTo(RECIPE["LEAN_VERSION"]));
            Assert.That(lean["LEAN_GITHASH"], Is.EqualTo(RECIPE["LEAN_GITHASH"]));
            foreach (var key in new[] { "LINUX_X64", "WIN_X64", "OSX_ARM64" })
                Assert.That(lean[$"LEAN_{key}"], Is.EqualTo($"{RECIPE[$"LEAN_{key}_FILE"]} {RECIPE[$"LEAN_{key}_SHA256"]}"));

            Assert.That(exports["MATHLIB_COMMIT"], Is.EqualTo(RECIPE["MATHLIB_COMMIT"]));
            Assert.That(exports["MATHLIB_REPO"], Is.EqualTo(RECIPE["MATHLIB_REPO"]));
        });
    }

    [Test]
    public void APlatformWithoutAToolchainHasNoSetTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileSet.Check("linux-arm64"), Is.Null);
            Assert.That(ProofProfileSet.Check("win-arm64"), Is.Null);
            Assert.That(ProofProfileSet.Check(ProofProfilePlatforms.WIN_X64)!.Parts().Select(part => part.Kind),
                Is.EqualTo(new[] { ProofProfilePartKind.Toolchain, ProofProfilePartKind.Library, ProofProfilePartKind.Module, ProofProfilePartKind.Loop, ProofProfilePartKind.Which }),
                "every part of the check profile, in the order they are made");
            Assert.That(ProofProfileSet.Check(ProofProfilePlatforms.WIN_X64)!.Pinned().Select(part => part.Kind),
                Is.EqualTo(Enum.GetValues<ProofProfilePartKind>().Except([ProofProfilePartKind.Release, ProofProfilePartKind.Cache])),
                "the parts a sweep spares: the check profile's, the statement check and the portable git, which a replay profile's parts are not");
            Assert.That(ProofProfilePlatforms.Current, Does.Match("^(win|linux|osx)-(x64|arm64)$"));
        });
    }

    [Test]
    public void ThePinnedModuleIsThatOfTheSourceTheAssemblyCarriesTest()
    {
        // A change of the source changes the compiled module: both pins move together, and what Lean makes
        // of the source is what a preparation on the build server says it is.
        Assert.That(ProofProfileSample.Digest(Encoding.UTF8.GetBytes(ProofLeanPrelude.Source())), Is.EqualTo(MODULE_SOURCE),
            "the module's source is another than the one ProofProfilePins.MODULE_SHA256 was compiled from");
    }

    [Test]
    public void ThePoolsProgramIsBuiltAgainForAnotherToolchainTest()
    {
        var keys = new[] { ProofProfilePlatforms.LINUX_X64, ProofProfilePlatforms.WIN_X64, ProofProfilePlatforms.OSX_ARM64 }
            .Select(platform => new ProofProfilePartLoop(ProofProfilePins.Toolchain(platform)!).Key).ToList();

        Assert.That(keys, Is.Unique.And.All.Match("^[0-9a-f]{64}$"));
    }

    #endregion

    #region Tools

    private static long Number(string name)
    {
        return long.Parse(RECIPE[name], CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, string> Pins(params string[] path)
    {
        return File.ReadAllLines(Path.Combine([ProofTestPaths.SolutionRoot(), "Proof", .. path]))
            .Where(line => line.Contains('=') && !line.StartsWith('#'))
            .ToDictionary(line => line[..line.IndexOf('=')], line => line[(line.IndexOf('=') + 1)..].Trim(), StringComparer.Ordinal);
    }

    #endregion
}
