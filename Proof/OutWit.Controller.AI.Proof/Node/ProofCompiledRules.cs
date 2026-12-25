using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a package of the compiled form must be before a node fetches anything for it: made for this controller's
/// version and for the activity that runs it, with a ticket, blobs named by their digests and sizes within the
/// bounds of a compiled form, Lean's version and commits in the form of ones, theorems and axioms that are names
/// (none that a program could take for one of its options), the challenge's export for an export, a batch of
/// modules for a replay, each once, and caps within the ceilings. A package that is not is refused whole, with a
/// code of the node faults and a sentence in fixed words.
/// </summary>
internal static partial class ProofCompiledRules
{
    #region Constants

    /// <summary>The most bytes of a profile's document a node takes: several times the largest revision's.</summary>
    public const long MAX_PROFILE_BYTES = 64L << 20;

    /// <summary>The most bytes of the blob of a manifest's modules: 20,000 modules of five digests and a name each.</summary>
    public const long MAX_MODULES_BYTES = 64L << 20;

    /// <summary>The most bytes of a compiled module's frame in that blob.</summary>
    public const int MAX_MODULE_FRAME_BYTES = 16 << 10;

    /// <summary>The memory ceiling of a copy's caps: 24 GiB.</summary>
    public const long MAX_MEMORY = (long)ProofReplayOptionsRules.MAX_MEMORY_CAP_MB << 20;

    /// <summary>The wall-clock ceiling of a copy's caps: eight hours.</summary>
    public const long MAX_WALL_SECONDS = ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES * 60L;

    private const int MAX_NAME_BYTES = ProofExportLimits.THEOREM_NAME_BYTES;

    #endregion

    #region Functions

    /// <summary>
    /// Holds a package to the rules.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="verification">The verification its activity makes: <c>export_compiled</c> or <c>fast</c>.</param>
    /// <exception cref="ProofPackageException">The package is refused.</exception>
    public static void Ensure(ProofCompiledPackageData package, string verification)
    {
        ArgumentNullException.ThrowIfNull(package);

        if (!string.Equals(package.RequiredControllerVersion, ControllerBuildInfo.VERSION, StringComparison.Ordinal))
            throw Refused(ProofResultWords.VERSION_MISMATCH, $"this node runs Proof {ControllerBuildInfo.VERSION}; the package was made for another version");

        if (!string.Equals(package.Verification, verification, StringComparison.Ordinal))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package asks for another verification than its activity makes");

        if (!ProofTickets.IsWellFormed(package.Ticket))
            throw Refused(ProofResultWords.TICKET_INVALID, "the package has no ticket in the form of one");

        if (!VersionPattern().IsMatch(package.Lean ?? "") || !CommitPattern().IsMatch(package.LeanGithash ?? "") || !CommitPattern().IsMatch(package.Mathlib ?? ""))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no Lean version, Lean build or Mathlib commit in the form of one");

        if (!IsBlob(package.ArchiveBlobId, package.ArchiveSha256, package.ArchiveBytes, ProofInputLimits.COMPILED_BYTES))
            throw Refused(package.ArchiveBytes > ProofInputLimits.COMPILED_BYTES ? ProofResultWords.PACKAGE_TOO_LARGE : ProofResultWords.PACKAGE_INVALID, "the package names no archive of compiled files within the bounds");

        if (!IsBlob(package.ModulesBlobId, package.ModulesSha256, package.ModulesBytes, MAX_MODULES_BYTES) || package.ModuleCount is < 1 or > ProofInputLimits.COMPILED_MODULES)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no blob of the manifest's modules within the bounds");

        if (package.Profile is { } profile && (!IsBlob(profile.BlobId, profile.Sha256, profile.Bytes, MAX_PROFILE_BYTES) || !ProofPackageCodec.IsDigest(profile.ManifestSha256)))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no profile's document within the bounds");

        if (!IsName(package.SolutionModule) || package.Theorems is not { Count: >= 1 and <= ProofExportLimits.THEOREMS } || package.Theorems.Any(theorem => !IsName(theorem))
            || package.Theorems.Distinct(StringComparer.Ordinal).Count() != package.Theorems.Count)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no solution module, or no theorems that are names, each once");

        if (package.PermittedAxioms is not { Count: <= 64 } || package.PermittedAxioms.Any(axiom => !IsName(axiom)))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package's permitted axioms are not at most 64 names");

        if (package.Caps is { } caps && (caps.MemoryBytes is < 0 or > MAX_MEMORY || caps.WallSeconds is < 0 or > MAX_WALL_SECONDS))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package's caps pass the ceilings");

        if (verification == ProofResultWords.EXPORT_COMPILED)
            EnsureExport(package);
        else
            EnsureBatch(package);
    }

    /// <summary>Whether a text is a name a node passes to a program: its parts joined by dots, none empty, nothing that is no part of a name, none that begins as an option.</summary>
    /// <param name="name">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsName(string? name)
    {
        return name is { Length: > 0 } && Encoding.UTF8.GetByteCount(name) <= MAX_NAME_BYTES && name[0] != '-'
               && name.Split('.').All(part => part.Length > 0 && part.All(character => !char.IsControl(character) && !char.IsWhiteSpace(character)));
    }

    #endregion

    #region Tools

    private static void EnsureExport(ProofCompiledPackageData package)
    {
        var challenge = package.Challenge;
        if (challenge == null || challenge.BlobId == Guid.Empty || !ProofPackageCodec.IsDigest(challenge.BlobSha256) || !ProofPackageCodec.IsDigest(challenge.Sha256)
            || challenge.Bytes is < 1 or > ProofExportLimits.EXPORT_BYTES || challenge.BlobBytes is < 1 or > ProofExportLimits.EXPORT_BYTES)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no challenge's export within the bounds");

        if (package.Batch is { Count: > 0 })
            throw Refused(ProofResultWords.PACKAGE_INVALID, "an export's package names modules to replay");
    }

    private static void EnsureBatch(ProofCompiledPackageData package)
    {
        if (package.Batch is not { Count: >= 1 } || package.Batch.Any(index => index < 0 || index >= package.ModuleCount)
            || package.Batch.Distinct().Count() != package.Batch.Count)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no modules to replay, each once, among the manifest's");

        if (package.Challenge != null)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "a replay's package names a challenge's export");
    }

    private static bool IsBlob(Guid blob, string? sha256, long bytes, long most)
    {
        return blob != Guid.Empty && ProofPackageCodec.IsDigest(sha256) && bytes >= 1 && bytes <= most;
    }

    private static ProofPackageException Refused(string code, string words)
    {
        return new ProofPackageException(code, words);
    }

    [GeneratedRegex("^[0-9]+\\.[0-9]+\\.[0-9]+(-rc[0-9]+)?$")]
    private static partial Regex VersionPattern();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex CommitPattern();

    #endregion
}
