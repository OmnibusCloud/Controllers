using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// How a reader checks a <c>replay</c>'s certificate alone, as the reader's script of the gates does it: the toolchains
/// by their official archives and digests (the revision's, for the challenge; the pinned one, for the comparator and
/// nanoda); in a checkout of Mathlib at the revision, Mathlib's cache; each module of the challenge elaborated under its
/// name with the challenge's options and thread stack; the challenge's export made with the names the comparator
/// exports, and its SHA-256 held to the certificate's; then <c>lake comparator</c> on the two exports, and
/// <c>nanoda_bin</c> with the configuration <c>Proof.Kernel</c> ran. Each step names its program, its version, its
/// arguments as a list, the digests it reads, and its resources apart from its mathematical parameters.
/// </summary>
internal static class ProofReplayRecipe
{
    #region Constants

    /// <summary>The challenge's export, as the reader names it.</summary>
    public const string CHALLENGE_FILE = "challenge.ndjson";

    /// <summary>The solution's export, as the reader names it.</summary>
    public const string SOLUTION_FILE = "solution.ndjson";

    /// <summary>nanoda's configuration, as the reader names it.</summary>
    public const string NANODA_FILE = "nanoda_config.json";

    /// <summary>Mathlib's repository, which a reader checks out at the revision in a folder of its own.</summary>
    public const string MATHLIB = "https://github.com/leanprover-community/mathlib4";

    #endregion

    #region Functions

    /// <summary>The reader's re-check of a run: the comparator's and nanoda's configurations, the toolchains, and the recipe.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="profile">The revision's profile: the settled one, or the <c>check</c> profile; null when it did not settle.</param>
    /// <param name="challengeSha256">The challenge's export's SHA-256; null when it did not settle.</param>
    /// <param name="exportSha256">The solution's export's SHA-256.</param>
    /// <param name="compare">The caps <c>compare</c> ran under; null when it never ran.</param>
    /// <param name="kernel">The caps <c>kernel</c> ran under; null when it never ran.</param>
    /// <returns>The re-check, its recipe there whenever the inputs are; the certificate's state nulls it where the contract says.</returns>
    public static ProofCertificateRecheckData Of(ProofReplayLedger ledger, ProofProfileData? profile, string? challengeSha256, string exportSha256, ProofCapsData? compare,
        ProofCapsData? kernel)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var inputs = ledger.Data.Inputs;
        var options = inputs.Options;
        var recheck = new ProofCertificateRecheckData
        {
            ComparatorConfig = new ProofCertificateComparatorData { ChallengeModule = ProofCompareRun.CHALLENGE_MODULE, SolutionModule = ProofCompareRun.SOLUTION_MODULE },
            NanodaConfig = new ProofCertificateNanodaData { Threads = ProofKernelRun.THREADS, Extensions = ["Nat", "String"] },
            Toolchains = Toolchains(profile)
        };

        if (profile is null || challengeSha256 is null)
            return recheck;

        var revision = inputs.Manifest.Lean;
        var pinned = ProofProfilePins.LEAN_VERSION;
        var challenge = inputs.Challenge;
        var modules = challenge.Modules.Select(module => module.Sha256).ToList();
        var recipe = new List<ProofCertificateRecipeStepData>
        {
            Step("git", "", ["fetch", "--depth", "1", MATHLIB, inputs.Manifest.Mathlib], [], 0, 0, 0),
            Step("git", "", ["checkout", "FETCH_HEAD"], [], 0, 0, 0),
            Step("lake", revision, ["exe", "cache", "get"], [], 0, 0, 0)
        };

        foreach (var module in challenge.Modules)
        {
            var path = module.Name.Replace('.', '/');
            var arguments = new List<string>();
            foreach (var option in challenge.Options)
                arguments.AddRange(["-D", $"{option.Name}={option.Value}"]);

            if (challenge.ThreadStackKb is { } stack)
                arguments.Add("--tstack=" + stack.ToString(System.Globalization.CultureInfo.InvariantCulture));

            arguments.AddRange(["-o", path + ".olean", path + ".lean"]);
            recipe.Add(Step("lean", revision, arguments, [module.Sha256], 1, 0, 0));
        }

        var names = ProofCompiledExport.Targets(inputs.Manifest.Theorems, ProofConfirmPolicy.Of(options.PermittedAxioms, options.AllowNative));
        recipe.Add(Step("leanexport", revision, [challenge.Modules[^1].Name, "--", .. names], modules, 1, 0, 0));
        recipe.Add(Step("sha256sum", "", [CHALLENGE_FILE], [challengeSha256], 1, 0, 0));
        recipe.Add(Step("lake", pinned, ["comparator", "--config", ProofCompareRun.CONFIG, "--challenge-from-export", CHALLENGE_FILE, "--solution-from-export", SOLUTION_FILE],
            [challengeSha256, exportSha256], 1, compare?.MemoryBytes ?? 0, compare?.WallSeconds ?? 0));
        recipe.Add(Step(ProofKernelRun.PROGRAM, ProofKernelRun.VERSION, [NANODA_FILE], [exportSha256], ProofKernelRun.THREADS, kernel?.MemoryBytes ?? 0, kernel?.WallSeconds ?? 0));
        recheck.Recipe = recipe;
        return recheck;
    }

    #endregion

    #region Tools

    /// <summary>The toolchains a reader fetches: the revision's for the challenge, the pinned one for the kernels, each by platform.</summary>
    private static List<ProofCertificateArchiveData> Toolchains(ProofProfileData? profile)
    {
        var pinned = ProofRunProvenance.Profile;
        var toolchains = new List<ProofCertificateArchiveData>();
        if (profile is not null && profile.Lean.Version != pinned.Lean.Version)
            toolchains.AddRange(Archives(profile.Lean.Version, profile.Lean.Archives));

        toolchains.AddRange(Archives(pinned.Lean.Version, pinned.Lean.Archives));
        return toolchains;
    }

    private static IEnumerable<ProofCertificateArchiveData> Archives(string lean, IEnumerable<ProofProfileArchiveData> archives)
    {
        return archives.OrderBy(archive => archive.Platform, StringComparer.Ordinal)
            .Select(archive => new ProofCertificateArchiveData { Lean = lean, Platform = archive.Platform, Url = archive.Url, Sha256 = archive.Sha256 });
    }

    private static ProofCertificateRecipeStepData Step(string program, string version, List<string> arguments, List<string> inputs, int threads, long memory, long wall)
    {
        return new ProofCertificateRecipeStepData { Program = program, Version = version, Arguments = arguments, Inputs = inputs, Threads = threads, MemoryBytes = memory, WallSeconds = wall };
    }

    #endregion
}
