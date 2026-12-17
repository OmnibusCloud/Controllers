using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The real <c>check</c> profile for the tests of the build server: the controller's own pins; the
/// library's archive, when a file of it is given, from that file, which the same run built, through a
/// server on the loopback address. Only the address and the hosts are others then: the SHA-256, the
/// size and the manifest are the controller's, and the file must match them as a node's would.
/// </summary>
internal static class ProofProfileReal
{
    #region Constants

    /// <summary>The category of the tests that run Lean: the three-platform job of the other workflow leaves them out by it.</summary>
    public const string LEAN = "Lean";

    /// <summary>Lean itself, the controller's module and one small import: on every platform.</summary>
    public const string SMALL = "LeanProfileSmall";

    /// <summary>Golden items on both paths: on the platforms whose build runner holds the profile in memory.</summary>
    public const string ITEMS = "LeanProfileItems";

    /// <summary>What Lean's programs do with long paths: on Windows.</summary>
    public const string PATHS = "LeanProfilePaths";

    /// <summary>A replay profile made, taken and used as deep as a client keeps it: on Windows.</summary>
    public const string DEEP = "LeanProfileDeep";

    /// <summary>The variable that names the store the workflow prepared the profile in.</summary>
    public const string ROOT_VARIABLE = "PROOF_PROFILE_ROOT";

    /// <summary>The variable that names the library's archive; none: the controller's own address.</summary>
    public const string LIBRARY_VARIABLE = "PROOF_PROFILE_LIBRARY";

    #endregion

    #region Functions

    /// <summary>
    /// The set of this platform.
    /// </summary>
    /// <param name="server">The server the library's archive comes from, when there is a file of it.</param>
    /// <param name="library">The file; null: the controller's own address.</param>
    /// <returns>The set.</returns>
    public static ProofProfileSet? Set(ProofProfileServer server, string? library)
    {
        var set = ProofProfileSet.Check(ProofProfilePlatforms.Current);
        if (set == null || library == null)
            return set;

        var pinned = set.Library;
        return new ProofProfileSet
        {
            Toolchain = set.Toolchain,
            Git = set.Git,
            ModuleSha256 = set.ModuleSha256,
            ModuleBytes = set.ModuleBytes,
            Library = new ProofProfileLibrary
            {
                Id = pinned.Id,
                Tree = pinned.Tree,
                Packed = pinned.Packed,
                UnpackedBytes = pinned.UnpackedBytes,
                Archive = new ProofProfileArchive
                {
                    Url = server.Serve("library", new ProofProfileServerFile(library)),
                    Sha256 = pinned.Archive.Sha256,
                    Bytes = pinned.Archive.Bytes,
                    Origins = new ProofProfileOrigins([], loopback: true)
                }
            }
        };
    }

    /// <summary>
    /// The profile the workflow prepared, held by the calling test; nothing may be left to fetch or build.
    /// Ignores the test on a developer's machine, where there is none.
    /// </summary>
    /// <returns>The answer, ready.</returns>
    public static ProofProfileAnswer Require()
    {
        var root = Environment.GetEnvironmentVariable(ROOT_VARIABLE);
        if (string.IsNullOrEmpty(root))
        {
            var message = $"The check profile is prepared on the build server alone ({ROOT_VARIABLE}).";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        using var server = new ProofProfileServer();
        using var fetcher = new ProofProfileFetcher();
        var set = Set(server, Environment.GetEnvironmentVariable(LIBRARY_VARIABLE) is { Length: > 0 } library ? library : null);
        var answer = new ProofProfilePreparation(set, new ProofProfileStore(new ProofProfileRootFixed(root!)), fetcher).RunAsync(null, CancellationToken.None).GetAwaiter().GetResult();
        Assert.That(answer.Reason, Is.Empty);
        Assert.That(answer.Report.Steps, Is.Empty, "the workflow prepared the profile before the tests");
        return answer;
    }

    #endregion
}
