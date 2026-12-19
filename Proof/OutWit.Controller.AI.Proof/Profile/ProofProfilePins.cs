using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The <c>check</c> profile, pinned: the official Lean release of each platform, Mathlib's compiled
/// files in the controller's own release, and the controller's compiled module; and the portable git a Windows node
/// without one makes a replay profile with. The figures are what
/// the recipe of the asset states (<c>OutWit.Controller.AI.Proof.Assets/mathlib/pins.env</c>) and the
/// build server holds its builds to; a test holds the two together.
/// </summary>
internal static class ProofProfilePins
{
    #region Constants

    /// <summary>The profile's id: a label for people.</summary>
    public const string ID = ProofCheckOptionsRules.DEFAULT_PROFILE;

    /// <summary>The Lean version.</summary>
    public const string LEAN_VERSION = "4.36.0";

    /// <summary>The commit that Lean release was built from.</summary>
    public const string LEAN_GITHASH = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9";

    /// <summary>Mathlib's tag.</summary>
    public const string MATHLIB_TAG = "v4.36.0";

    /// <summary>Mathlib's commit.</summary>
    public const string MATHLIB_COMMIT = "fc4f59e577feb1a4956671bc04ac18aaaf8cd842";

    /// <summary>
    /// The SHA-256 of the environment's manifest: the profile's identity, which the challenge keys of a
    /// run are made with (<see cref="Model.Keys.ProofKeys.Challenge"/>).
    /// </summary>
    public const string MANIFEST_SHA256 = "e51aee6f95830d74f1a247f177812caff9813077f5767735f6b67142eacfdf96";

    /// <summary>
    /// Whether the profile's compiled files were made again from Mathlib's sources and were the same bytes: Mathlib's
    /// revision was built once from source with this Lean, and of each of its 9,117 modules the <c>.olean</c>,
    /// <c>.olean.server</c>, <c>.olean.private</c>, <c>.ilean</c> and <c>.ir</c> files were equal, 45,585 files in all.
    /// The <c>.ir.sig</c> files, which the manifest lists as well, were not compared.
    /// </summary>
    public const bool REPRODUCED_FROM_SOURCE = true;

    /// <summary>The SHA-256 of the manifest's lines of the compiled modules' first part (<c>.olean</c>).</summary>
    public const string MANIFEST_OLEAN_SHA256 = "9af4455c7d5527e76de2650f363b540b53f71b416a309ae58817447edb9f9bf9";

    /// <summary>The SHA-256 of the manifest's lines of the <c>.olean.server</c> files.</summary>
    public const string MANIFEST_OLEAN_SERVER_SHA256 = "e727bdc3716d08094502f3212492c6a4d28b4d84c810a2ae3116fb936be671b4";

    /// <summary>The SHA-256 of the manifest's lines of the <c>.olean.private</c> files.</summary>
    public const string MANIFEST_OLEAN_PRIVATE_SHA256 = "5675024c0b3db4ce524f82d5cb94e2733165b9b685df1e789750bd1a7917ca27";

    /// <summary>The SHA-256 of the manifest's lines of the code Lean's interpreter runs: the <c>.ir</c> files and their signatures, <c>.ir.sig</c>.</summary>
    public const string MANIFEST_IR_SHA256 = "2a3630a1b70fd2ab3ad06a10b87a08911a5b5218dce5163cdf365d2c2f40e3a0";

    /// <summary>The SHA-256 of the controller's own Lean module as this Lean compiles it, on every platform.</summary>
    public const string MODULE_SHA256 = "06262b9c3c81c762f9dcea8ab14b1071bcfa3a3d43058a454f080487248ec9ae";

    /// <summary>The size of the compiled module.</summary>
    public const long MODULE_BYTES = 357_416;

    /// <summary>The release of the asset.</summary>
    public const string ASSET_RELEASE = "proof-mathlib-v4.36.0-fc4f59e5";

    /// <summary>The version of Git for Windows whose portable build is pinned.</summary>
    public const string GIT_VERSION = "2.56.1.windows.2";

    private const string LEAN_RELEASE = "https://github.com/leanprover/lean4/releases/download/v" + LEAN_VERSION + "/";
    private const string GIT_RELEASE = "https://github.com/git-for-windows/git/releases/download/v" + GIT_VERSION + "/";
    private const string ASSET_URL = "https://github.com/OmnibusCloud/Controllers/releases/download/" + ASSET_RELEASE + "/" + ASSET_RELEASE + ".tar";

    #endregion

    #region Functions

    /// <summary>
    /// The toolchain of a platform.
    /// </summary>
    /// <param name="platform">The platform, as a runtime identifier.</param>
    /// <returns>The toolchain; null when none is pinned for the platform.</returns>
    public static ProofProfileToolchain? Toolchain(string platform)
    {
        return platform switch
        {
            ProofProfilePlatforms.LINUX_X64 => Toolchain("lean-4.36.0-linux.tar.zst", 607_649_028, "2b7ab1ed8b92d2e6abfaf41344823b510064dbc9c0260cac73eb496ab2dea6eb",
                18_261, 3_216_410_922, 96, "5ae2f2c9328047af9c3c535e52deb30a5fa6192fd63ff89820f9595a37d7db29"),
            ProofProfilePlatforms.WIN_X64 => Toolchain("lean-4.36.0-windows.tar.zst", 615_922_273, "8b910f5395fe13b70f2f662831e3fdbd523686e4ec999919927b1c18b505b696",
                18_251, 3_392_016_247, 96, "54075b244296f1b44d3f6ba400a9e36b1e48bab093ad81edd78858cd80666d08"),
            ProofProfilePlatforms.OSX_ARM64 => Toolchain("lean-4.36.0-darwin_aarch64.tar.zst", 637_952_376, "49acada8749ad1343eff1224a3d2510ac61ed53363d37b5e738e8c587e7deabd",
                18_224, 3_200_967_097, 96, "4dc26005d8f75355d81c8f1e6c107aed460e6616c6b2cd344734735c3d41e7f3"),
            _ => null
        };
    }

    /// <summary>
    /// The portable git of a platform: MinGit, the build of Git for Windows its publisher makes for other programs to
    /// carry, fetched from the publisher's own release and not passed on by anybody here. The release's notes list
    /// the same SHA-256 as GitHub states for the file.
    /// </summary>
    /// <param name="platform">The platform, as a runtime identifier.</param>
    /// <returns>The release; null where none is pinned: on Linux and macOS git is the machine's or there is none.</returns>
    public static ProofProfileToolchain? Git(string platform)
    {
        return platform != ProofProfilePlatforms.WIN_X64
            ? null
            : new ProofProfileToolchain
            {
                Version = GIT_VERSION,
                Archive = new ProofProfileArchive
                {
                    Url = GIT_RELEASE + "MinGit-2.56.1.2-64-bit.zip", Sha256 = "e9a9cad9be796c049d2bf709aadb728d85615011675b8e0c67548bda66f30d28", Bytes = 52_686_313
                },
                Tree = new ProofProfileTree { Files = 332, Bytes = 128_228_921, Longest = 63, Sha256 = "ffb7495622b9777a0099b94a1210501e0e53fdebd9b7f4047ab4e57ee4b3cb60" }
            };
    }

    #endregion

    #region Tools

    private static ProofProfileToolchain Toolchain(string file, long archiveBytes, string archiveSha256, int files, long bytes, int longest, string listSha256)
    {
        return new ProofProfileToolchain
        {
            Version = LEAN_VERSION,
            Archive = new ProofProfileArchive { Url = LEAN_RELEASE + file, Sha256 = archiveSha256, Bytes = archiveBytes },
            Tree = new ProofProfileTree { Files = files, Bytes = bytes, Longest = longest, Sha256 = listSha256 }
        };
    }

    #endregion

    #region Properties

    /// <summary>Mathlib's compiled files.</summary>
    public static ProofProfileLibrary Library { get; } = new()
    {
        Id = ID,
        Archive = new ProofProfileArchive { Url = ASSET_URL, Sha256 = "e8cdabdc9cbedc4143a05a3f0fa89e0eac840cd5ab2f70cce60a4d1537bf24e5", Bytes = 474_778_624 },
        Tree = new ProofProfileTree { Files = 45_585, Bytes = 6_213_035_400, Longest = 125, Sha256 = MANIFEST_SHA256 },
        Packed = 9_117,
        UnpackedBytes = 7_032_216_931
    };

    /// <summary>
    /// The axioms of the profile a theorem can rest on, by name: every axiom of the environment an item is
    /// elaborated in that is not marked unsafe. A test reads them from Lean.
    /// </summary>
    public static IReadOnlyList<string> Axioms { get; } = [ProofAxioms.CHOICE, ProofAxioms.QUOT_SOUND, ProofAxioms.PROPEXT, ProofAxioms.SORRY];

    #endregion
}
