using System.Text;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What a package of the full stage must be before a node works on it: everything it says is looked
/// at before anything is fetched. One that is not what it must be is refused whole, with a code of
/// the node faults and a sentence in fixed words.
/// </summary>
internal static class ProofReplayPackageRules
{
    #region Constants

    /// <summary>The longest Lean version or git hash a package may name.</summary>
    public const int MAX_LEAN_CHARACTERS = ProofExportLimits.META_CHARACTERS;

    #endregion

    #region Functions

    /// <summary>
    /// Holds a package to the rules.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="verification">What the activity does: <c>compare</c> or <c>kernel</c>.</param>
    /// <exception cref="ProofPackageException">This node does not work on the package.</exception>
    public static void EnsureAcceptable(ProofVerificationPackageData package, string verification)
    {
        ArgumentNullException.ThrowIfNull(package);

        // One controller version a job: a node on another one would run other code on the same export.
        if (!string.Equals(package.RequiredControllerVersion, ControllerBuildInfo.VERSION, StringComparison.Ordinal))
            throw Refused(ProofResultWords.VERSION_MISMATCH, $"this node runs Proof {ControllerBuildInfo.VERSION}; the package was made for another version");

        if (!string.Equals(package.Verification, verification, StringComparison.Ordinal))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package asks for another verification than its activity makes");

        if (!ProofTickets.IsWellFormed(package.Ticket))
            throw Refused(ProofResultWords.TICKET_INVALID, "the package has no ticket in the form of one");

        if (package.ExportBlobId == Guid.Empty || !ProofPackageCodec.IsDigest(package.ExportBlobSha256) || !ProofPackageCodec.IsDigest(package.ExportSha256))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no blob of the export, or no digest of it");

        if (package.ExportCompression is not (ProofRunWords.ZSTD or ProofRunWords.NONE))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no compression of the export a node reads");

        if (package.ExportBytes < 1 || package.ExportBlobBytes < 1)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no size of the export");

        if (package.ExportBytes > ProofExportLimits.EXPORT_BYTES || package.ExportBlobBytes > ProofExportLimits.BLOB_BYTES)
            throw Refused(ProofResultWords.PACKAGE_TOO_LARGE, $"the package names an export past the {ProofExportLimits.EXPORT_BYTES} bytes a node reads");

        if (package.ExportCompression == ProofRunWords.NONE && (package.ExportBlobBytes != package.ExportBytes || package.ExportBlobSha256 != package.ExportSha256))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names a plain export whose blob is not the export");

        if (verification == ProofResultWords.COMPARE)
            EnsureChallenge(package);

        if (!Named(package.Lean) || !Named(package.LeanGithash))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no Lean version or git hash the export's first line must name");

        if (package.Theorems is not { Count: > 0 and <= ProofExportLimits.THEOREMS }
            || package.Theorems.Any(theorem => theorem is not { Length: > 0 } || Encoding.UTF8.GetByteCount(theorem) > ProofExportLimits.THEOREM_NAME_BYTES)
            || package.Theorems.Distinct(StringComparer.Ordinal).Count() != package.Theorems.Count)
            throw Refused(ProofResultWords.PACKAGE_INVALID, $"the package names no main theorem, more than {ProofExportLimits.THEOREMS}, one twice, or one past {ProofExportLimits.THEOREM_NAME_BYTES} bytes");

        if (!ProofReplayCaps.InRange(package.Caps))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no caps, or caps past the ceilings of 24 GiB and eight hours");

        // The policy's list is held to the rule of the job's options, which made it.
        if (ProofReplayOptionsRules.Check(new ProofReplayOptionsData { PermittedAxioms = package.PermittedAxioms }) is { Count: > 0 } problems)
            throw Refused(ProofResultWords.PACKAGE_INVALID, problems[0]);
    }

    #endregion

    #region Tools

    private static void EnsureChallenge(ProofVerificationPackageData package)
    {
        if (package.ChallengeExportBlobId == Guid.Empty || !ProofPackageCodec.IsDigest(package.ChallengeExportSha256))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no blob of the challenge's export, or no digest of it");

        if (package.ChallengeExportBytes is < 1 or > ProofExportLimits.EXPORT_BYTES)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no size of the challenge's export a node reads");
    }

    /// <summary>A Lean version or a git hash: one to 64 letters, digits, dots, hyphens, plus signs.</summary>
    private static bool Named(string? text)
    {
        return text is { Length: > 0 and <= MAX_LEAN_CHARACTERS } && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '+');
    }

    private static ProofPackageException Refused(string code, string words)
    {
        return new ProofPackageException(code, words);
    }

    #endregion
}
