using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// What a package must be before a node works on it. Everything its reference says is looked at before
/// anything is fetched; its blob is then held to the reference before an entry is read. A package that
/// is not what it says is refused whole, with a code of the node faults and a sentence in fixed words.
/// </summary>
internal static class ProofPackageRules
{
    #region Constants

    private const int SHOWN_VERSION_CHARACTERS = 32;

    #endregion

    #region Functions

    /// <summary>
    /// Holds a package's reference to the rules.
    /// </summary>
    /// <param name="package">The reference.</param>
    /// <param name="verifications">What the activity does: the words the package may name.</param>
    /// <exception cref="ProofPackageException">This node does not work on the package.</exception>
    public static void EnsureAcceptable(ProofBatchData package, IReadOnlyCollection<string> verifications)
    {
        // One controller version a job: a node on another one would run other code on the same entries.
        if (!string.Equals(package.RequiredControllerVersion, ControllerBuildInfo.VERSION, StringComparison.Ordinal))
            throw Refused(ProofResultWords.VERSION_MISMATCH, $"this node runs Proof {ControllerBuildInfo.VERSION}; the package was made for {Shown(package.RequiredControllerVersion)}");

        if (!verifications.Contains(package.Verification, StringComparer.Ordinal))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package asks for another verification than its activity makes");

        if (!ProofTickets.IsWellFormed(package.Ticket))
            throw Refused(ProofResultWords.TICKET_INVALID, "the package has no ticket in the form of one");

        if (package.EntriesBlobId == Guid.Empty || package.EntriesBytes < 1)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no blob of entries, or no size of it");

        if (!ProofPackageCodec.IsDigest(package.EntriesSha256) || !ProofPackageCodec.IsDigest(package.IndexDigest))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no digest of its blob, or none of its entries");

        if (package.EntryCount < 1)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no entries");

        if (package.EntryCount > ProofPackageCodec.MAX_ENTRIES || package.EntriesBytes > ProofPackageCodec.MAX_ENTRIES_BLOB_BYTES)
            throw Refused(ProofResultWords.PACKAGE_TOO_LARGE, $"the package names {package.EntryCount} entries in {package.EntriesBytes} bytes; a node takes at most {ProofPackageCodec.MAX_ENTRIES} in {ProofPackageCodec.MAX_ENTRIES_BLOB_BYTES}");

        if (!ProofExportNames.IsWellFormed(package.ExportBlobIds, ProofExportNames.OF_AN_ENTRY * package.EntryCount))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names an export twice, or without its blob, or more exports than its entries can need");

        if (package.Options == null || ProofCheckOptionsRules.Check(package.Options).Count > 0)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package carries no options, or options out of their range");

        if (!string.Equals(package.ProfileManifestSha256, ProofProfilePins.MANIFEST_SHA256, StringComparison.Ordinal))
            throw Refused(ProofResultWords.PROFILE_UNAVAILABLE, "the package was made for another profile than this controller has");
    }

    /// <summary>
    /// Holds the exports a package's entries need to those its reference names: one that is not named may not
    /// be here, or not for long, and nothing of the package is worked on.
    /// </summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="package">The reference.</param>
    /// <param name="entries">The entries, whose own exports are well formed.</param>
    /// <exception cref="ProofPackageException">An entry needs an export the reference does not name.</exception>
    public static void EnsureNamed<T>(ProofBatchData package, IEnumerable<T> entries) where T : class
    {
        var named = (package.ExportBlobIds ?? []).ToHashSet();
        if (ProofExportNames.Needed(entries)?.TrueForAll(named.Contains) == false)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "an entry of the package needs an export the package does not name");
    }

    /// <summary>
    /// Holds a package's blob to its reference: its size and its SHA-256.
    /// </summary>
    /// <param name="package">The reference.</param>
    /// <param name="path">The blob's file.</param>
    /// <exception cref="ProofPackageException">The blob is not the one the reference names.</exception>
    public static void EnsureBlob(ProofBatchData package, string path)
    {
        EnsureFile(path, package.EntriesBytes, package.EntriesSha256, "the package's blob");
    }

    /// <summary>
    /// Holds a fetched file to what its record states.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="bytes">The size stated.</param>
    /// <param name="sha256">The digest stated.</param>
    /// <param name="what">What it is, for the refusal's words.</param>
    /// <exception cref="ProofPackageException">The file is of another size or another digest, or cannot be read.</exception>
    public static void EnsureFile(string path, long bytes, string sha256, string what)
    {
        try
        {
            if (new FileInfo(path).Length != bytes || !string.Equals(ProofPackageCodec.HashFile(path), sha256, StringComparison.Ordinal))
                throw Refused(ProofResultWords.PACKAGE_HASH_MISMATCH, $"{what} is not of the size and the SHA-256 its record names");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw Refused(ProofResultWords.PACKAGE_UNREADABLE, $"{what} cannot be read");
        }
    }

    #endregion

    #region Tools

    private static ProofPackageException Refused(string code, string words)
    {
        return new ProofPackageException(code, words);
    }

    private static string Shown(string? version)
    {
        if (string.IsNullOrEmpty(version))
            return "a controller that names no version";

        var shown = version.Length > SHOWN_VERSION_CHARACTERS ? version[..SHOWN_VERSION_CHARACTERS] : version;
        return "Proof " + string.Concat(shown.Select(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '+' ? character : '?'));
    }

    #endregion
}
