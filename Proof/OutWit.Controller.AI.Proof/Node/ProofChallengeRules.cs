using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a node holds a <c>replay</c> challenge's package to before it fetches anything: the controller's version, a
/// ticket, a Lean version, build and Mathlib commit of their forms, a profile's record within the bounds, the modules
/// (1 to 16, names unique, each text at most 64 KiB of the SHA-256 the package names) passing the challenge's rules
/// (<see cref="ProofChallengeModules"/>), options of the allow-list with values of their kind, a thread stack within its
/// ceiling, the theorems and the axiom policy as names, and the caps within the ceilings.
/// </summary>
internal static partial class ProofChallengeRules
{
    #region Constants

    /// <summary>The most bytes of a module's text.</summary>
    public const int MAX_MODULE_BYTES = ProofLangLimits.MODULE_BYTES;

    #endregion

    #region Functions

    /// <summary>
    /// Holds a package to the rules.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <exception cref="ProofPackageException">It breaks one: the code and the words of which.</exception>
    public static void Ensure(ProofChallengePackageData package)
    {
        ArgumentNullException.ThrowIfNull(package);

        if (!string.Equals(package.RequiredControllerVersion, ControllerBuildInfo.VERSION, StringComparison.Ordinal))
            throw Refused(ProofResultWords.VERSION_MISMATCH, $"this node runs Proof {ControllerBuildInfo.VERSION}; the package was made for another version");

        if (!ProofTickets.IsWellFormed(package.Ticket))
            throw Refused(ProofResultWords.TICKET_INVALID, "the package has no ticket in the form of one");

        if (!VersionPattern().IsMatch(package.Lean ?? "") || !CommitPattern().IsMatch(package.LeanGithash ?? "") || !CommitPattern().IsMatch(package.Mathlib ?? ""))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no Lean version, Lean build or Mathlib commit in the form of one");

        if (package.Profile is { } profile && (profile.BlobId == Guid.Empty || !ProofPackageCodec.IsDigest(profile.Sha256) || profile.Bytes is < 1 or > ProofCompiledRules.MAX_PROFILE_BYTES
                                                || !ProofPackageCodec.IsDigest(profile.ManifestSha256)))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no profile's document within the bounds");

        EnsureModules(package);

        if (package.Options is not { Count: <= 16 } || package.Options.Any(option => !IsOption(option?.Name, option?.Value)))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package's options are not of the allow-list, or their values not of their kind");

        if (package.ThreadStackKb is < 1 or > ProofInputLimits.THREAD_STACK_KB)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package's thread stack is past its ceiling");

        if (package.Theorems is not { Count: >= 1 and <= ProofExportLimits.THEOREMS } || package.Theorems.Any(theorem => !ProofCompiledRules.IsName(theorem))
            || package.Theorems.Distinct(StringComparer.Ordinal).Count() != package.Theorems.Count)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no theorems that are names, each once");

        if (package.PermittedAxioms is not { Count: <= 64 } || package.PermittedAxioms.Any(axiom => !ProofCompiledRules.IsName(axiom)))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package's permitted axioms are not at most 64 names");

        if (package.Caps is { } caps && (caps.MemoryBytes is < 0 or > ProofCompiledRules.MAX_MEMORY || caps.WallSeconds is < 0 or > ProofCompiledRules.MAX_WALL_SECONDS))
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package's caps pass the ceilings");

        // The texts are code: a node runs what the host's preflight let through, and holds it to the same rules first.
        if (ProofChallengeModules.Check(package.Modules, package.Theorems).Count > 0)
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the challenge's modules break the rules of a challenge");
    }

    /// <summary>Whether an option is of the allow-list with a value of its kind: a flag, or a whole number of at most ten million.</summary>
    /// <param name="name">The option's name.</param>
    /// <param name="value">Its value as text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsOption(string? name, string? value)
    {
        if (name is null || value is null || !ProofInputLimits.CHALLENGE_OPTIONS.Contains(name, StringComparer.Ordinal))
            return false;

        return name is "autoImplicit" or "relaxedAutoImplicit"
            ? value is "true" or "false"
            : value.Length is >= 1 and <= 8 && value.All(char.IsAsciiDigit) && long.Parse(value, System.Globalization.CultureInfo.InvariantCulture) <= ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING;
    }

    #endregion

    #region Tools

    private static void EnsureModules(ProofChallengePackageData package)
    {
        if (package.Modules is not { Count: >= 1 and <= ProofInputLimits.CHALLENGE_MODULES })
            throw Refused(ProofResultWords.PACKAGE_INVALID, "the package names no challenge of 1 to 16 modules");

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in package.Modules)
        {
            if (module is null || !ProofCompiledRules.IsName(module.Name) || !names.Add(module.Name) || module.Text is null || Encoding.UTF8.GetByteCount(module.Text) > MAX_MODULE_BYTES)
                throw Refused(ProofResultWords.PACKAGE_INVALID, "the challenge's modules are not each a name, once, with a text of at most 64 KiB");

            if (!string.Equals(ProofChallengeModules.Digest(module.Text), module.Sha256, StringComparison.Ordinal))
                throw Refused(ProofResultWords.PACKAGE_HASH_MISMATCH, "a module's text is not of the SHA-256 the package names");
        }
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
