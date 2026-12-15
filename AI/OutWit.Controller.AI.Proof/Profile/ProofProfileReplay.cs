using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A replay profile as a node takes it from its document (<c>proof-profile/1</c>): the revision's official Lean
/// release for this machine's platform, by the SHA-256 GitHub states for it, and Mathlib's compiled files of the
/// revision, every packed file by its key in Mathlib's cache with its SHA-256 and size, and the manifest the
/// unpacked files must make. A document that does not hold these in the form a node fetches by is refused before
/// anything is fetched: it comes from the host, and it is still held to every rule a fetch depends on.
/// </summary>
internal sealed partial class ProofProfileReplay
{
    #region Constants

    /// <summary>Mathlib's cache: the one endpoint a replay profile's files are fetched from (its own builds write there).</summary>
    public const string ENDPOINT = "https://cache.mathlib.org";

    /// <summary>The most packed files a profile may name: several times the largest revision's.</summary>
    public const int MOST_FILES = 50_000;

    /// <summary>The most bytes the packed files may have together.</summary>
    public const long MOST_BYTES = 8L << 30;

    /// <summary>The container of Mathlib's cache its own builds write: of its master, its staging and its release tags.</summary>
    public const string CONTAINER = "mathlib4-master";

    /// <summary>
    /// The longest path below an environment's folder: 125 in Mathlib's revisions for Lean 4.35.0, 4.36.0-rc1 and 4.36.0.
    /// A profile's document does not name its files, so a store is held to this before anything is fetched, and to the
    /// revision's own names as soon as its packed files are here (<see cref="ProofProfilePartCache"/>).
    /// </summary>
    public const int LONGEST = 125;

    private static readonly ProofProfileOrigins CACHE = new([new Uri(ENDPOINT).Host]);

    #endregion

    #region Functions

    /// <summary>
    /// Reads the replay profile of a document for a platform.
    /// </summary>
    /// <param name="profile">The document.</param>
    /// <param name="platform">The platform, as a runtime identifier.</param>
    /// <param name="problem">Why it is refused, in words; null when it is taken.</param>
    /// <param name="origins">Where the packed files may come from; null: Mathlib's cache.</param>
    /// <returns>The profile; null when it is refused.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static ProofProfileReplay? Of(ProofProfileData profile, string platform, out string? problem, ProofProfileOrigins? origins = null)
    {
        ArgumentNullException.ThrowIfNull(profile);

        problem = Refusal(profile, platform, origins == null);
        if (problem != null)
            return null;

        var archive = profile.Lean.Archives.Single(archive => archive.Platform == platform);
        return new ProofProfileReplay
        {
            Id = profile.Id,
            Version = profile.Lean.Version,
            Githash = profile.Lean.Githash,
            Mathlib = profile.Mathlib.Commit,
            Archive = new ProofProfileArchive { Url = archive.Url, Sha256 = archive.Sha256, Bytes = archive.Bytes },
            Endpoint = profile.Cache.Endpoint.TrimEnd('/') + "/" + profile.Cache.Container + "/f/",
            Origins = origins ?? CACHE,
            Packed = [.. profile.Cache.Ltar.Select(file => new ProofProfileArchive { Url = file.Key, Sha256 = file.Sha256, Bytes = file.Bytes })],
            ManifestSha256 = profile.Environment.ManifestSha256,
            Files = profile.Environment.Files,
            Bytes = profile.Environment.Bytes
        };
    }

    /// <summary>
    /// A revision's release alone, before its compiled files are known: what a node that makes the revision's
    /// profile with Mathlib's own tool prepares first.
    /// </summary>
    /// <param name="version">The revision's Lean version.</param>
    /// <param name="githash">The commit that Lean release was built from.</param>
    /// <param name="mathlib">Mathlib's revision.</param>
    /// <param name="archive">The release's archive for this machine's platform, as GitHub states it.</param>
    /// <returns>The profile, which names no compiled files.</returns>
    public static ProofProfileReplay Release(string version, string githash, string mathlib, ProofProfileArchive archive)
    {
        return new ProofProfileReplay
        {
            Id = IdOf(version, mathlib), Version = version, Githash = githash, Mathlib = mathlib, Archive = archive, Endpoint = ENDPOINT + "/" + CONTAINER + "/f/",
            Origins = CACHE, Packed = [], ManifestSha256 = "", Files = 0, Bytes = 0
        };
    }

    /// <summary>A profile's id: a label for people, of its Lean version and the first eight digits of its revision.</summary>
    /// <param name="version">The Lean version.</param>
    /// <param name="mathlib">Mathlib's revision.</param>
    /// <returns>The id.</returns>
    public static string IdOf(string version, string mathlib)
    {
        return $"lean-{version}-mathlib-{mathlib[..Math.Min(8, mathlib.Length)]}";
    }

    /// <summary>The address of a packed file, by its key.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The address.</returns>
    public string AddressOf(string key)
    {
        return Endpoint + key + ProofProfileLibrary.PACKED_SUFFIX;
    }

    #endregion

    #region Tools

    private static string? Refusal(ProofProfileData profile, string platform, bool mathlibs)
    {
        if (!VersionPattern().IsMatch(profile.Lean.Version) || !CommitPattern().IsMatch(profile.Lean.Githash) || !CommitPattern().IsMatch(profile.Mathlib.Commit))
            return "its Lean version, its build or its revision is not in the form of one";

        var archives = profile.Lean.Archives.Where(archive => archive.Platform == platform).ToList();
        if (archives.Count != 1)
            return $"it names {archives.Count} Lean archives for {platform}, not one";

        var archive = archives[0];
        if (!ProofPackageCodec.IsDigest(archive.Sha256) || archive.Bytes < 1 || !Uri.TryCreate(archive.Url, UriKind.Absolute, out var address)
            || ProofProfileOrigins.GitHub.Refusal(address) != null || !address.AbsolutePath.StartsWith($"/leanprover/lean4/releases/download/v{profile.Lean.Version}/", StringComparison.Ordinal))
            return "its Lean archive for this platform is not an official release's asset with a digest";

        if (mathlibs && profile.Cache.Endpoint.TrimEnd('/') != ENDPOINT)
            return "its compiled files are not from Mathlib's cache";

        if (!ContainerPattern().IsMatch(profile.Cache.Container))
            return "its cache's container is not a plain name";

        var files = profile.Cache.Ltar;
        if (files.Count is < 1 or > MOST_FILES || files.Any(file => !KeyPattern().IsMatch(file.Key) || !ProofPackageCodec.IsDigest(file.Sha256) || file.Bytes < 1)
            || files.Select(file => file.Key).Distinct(StringComparer.Ordinal).Count() != files.Count || files.Sum(file => file.Bytes) > MOST_BYTES)
            return "its packed files are not each a key, a digest and a size, each once, within the bounds";

        if (!ProofPackageCodec.IsDigest(profile.Environment.ManifestSha256) || profile.Environment.Files < 1 || profile.Environment.Bytes < 1)
            return "it names no manifest of its environment";

        return null;
    }

    [GeneratedRegex("^[0-9]+\\.[0-9]+\\.[0-9]+(-rc[0-9]+)?$")]
    private static partial Regex VersionPattern();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex CommitPattern();

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,62}$")]
    private static partial Regex ContainerPattern();

    [GeneratedRegex("^[0-9a-f]{1,64}$")]
    private static partial Regex KeyPattern();

    #endregion

    #region Properties

    /// <summary>The profile's id: a label for people.</summary>
    public required string Id { get; init; }

    /// <summary>The revision's Lean version.</summary>
    public required string Version { get; init; }

    /// <summary>The commit that Lean release was built from.</summary>
    public required string Githash { get; init; }

    /// <summary>Mathlib's revision.</summary>
    public required string Mathlib { get; init; }

    /// <summary>The Lean release's archive for this machine's platform.</summary>
    public required ProofProfileArchive Archive { get; init; }

    /// <summary>Where a packed file is fetched from, up to its key.</summary>
    public required string Endpoint { get; init; }

    /// <summary>The hosts the packed files may come from.</summary>
    public required ProofProfileOrigins Origins { get; init; }

    /// <summary>The packed files: each by its key (in <see cref="ProofProfileArchive.Url"/>), its SHA-256 and its size.</summary>
    public required IReadOnlyList<ProofProfileArchive> Packed { get; init; }

    /// <summary>The SHA-256 of the environment's manifest: what the unpacked files must make, and the profile's identity.</summary>
    public required string ManifestSha256 { get; init; }

    /// <summary>The files of the environment.</summary>
    public required int Files { get; init; }

    /// <summary>The bytes of the environment.</summary>
    public required long Bytes { get; init; }

    #endregion
}
