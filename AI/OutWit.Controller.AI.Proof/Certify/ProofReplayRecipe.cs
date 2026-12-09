using System.Globalization;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Settlement;
using static OutWit.Controller.AI.Proof.Certify.ProofReplayRecipeSteps;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// How a reader checks a <c>replay</c>'s certificate alone, from an empty folder, with nothing but the certificate, the
/// challenge's texts it carries and the project's blob, which the reader puts into the folder under the name the recipe
/// checks it by:
/// <list type="number">
/// <item>each toolchain of <c>toolchains</c> (the revision's, for the challenge and the compiled files; the pinned one,
/// for the comparator and nanoda) fetched from its official archive, held to its SHA-256 and unpacked into
/// <c>lean-&lt;version&gt;</c>;</item>
/// <item>the solution's export: the export form's blob held to its digest, unpacked when it is zstd and held again; the
/// compiled form's archive held to its digest and unpacked to the manifest's files only, each held to its digest;</item>
/// <item>Mathlib at the revision in a repository of its own, and its official cache by the revision's <c>lake</c>;</item>
/// <item>the compiled form's export made from the files by the revision's <c>leanexport</c>, as a node makes it, the
/// files' folder on the search path after Mathlib's, and held to the certificate's digest;</item>
/// <item>each module of the challenge written under its name and held to its digest, elaborated in order with the
/// challenge's options and thread stack, the challenge's folder on the search path after Mathlib's; the last exported
/// with the names the comparator exports into <c>challenge.ndjson</c> and held to the certificate's digest;</item>
/// <item><c>comparator.json</c> and nanoda's configuration written as the verifications ran with them; then
/// <c>lake comparator</c> and <c>nanoda_bin</c> of the pinned toolchain, each repeating its verification.</item>
/// </list>
/// The comparator runs in Lake's own sandbox on Linux and with <c>--inadvisably-no-sandbox</c> elsewhere, which the
/// recipe says by two steps for the platforms apart.
/// </summary>
internal static class ProofReplayRecipe
{
    #region Constants

    /// <summary>The challenge's export, as the reader names it.</summary>
    public const string CHALLENGE_FILE = "challenge.ndjson";

    /// <summary>The solution's export, as the reader names it.</summary>
    public const string SOLUTION_FILE = "solution.ndjson";

    /// <summary>The export form's blob when it is zstd, as the reader names it.</summary>
    public const string SOLUTION_PACKED = "solution.ndjson.zst";

    /// <summary>The compiled form's archive, as the reader names it.</summary>
    public const string ARCHIVE_FILE = "compiled.zip";

    /// <summary>nanoda's configuration, as the reader names it.</summary>
    public const string NANODA_FILE = "nanoda_config.json";

    /// <summary>Mathlib's repository, which a reader checks out at the revision in a folder of its own.</summary>
    public const string MATHLIB = "https://github.com/leanprover-community/mathlib4";

    /// <summary>The folder of Mathlib's checkout.</summary>
    public const string MATHLIB_FOLDER = "mathlib4";

    /// <summary>The folder the challenge's modules are written to.</summary>
    public const string CHALLENGE_FOLDER = "challenge";

    /// <summary>The folder the compiled files are unpacked to.</summary>
    public const string COMPILED_FOLDER = "compiled";

    private const string NO_SANDBOX = "--inadvisably-no-sandbox";

    #endregion

    #region Functions

    /// <summary>The reader's re-check of a run: the comparator's and nanoda's configurations, the toolchains, and the recipe.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="profile">The revision's profile: the settled one, or the <c>check</c> profile; null when it did not settle.</param>
    /// <param name="challengeSha256">The challenge's export's SHA-256; null when it did not settle.</param>
    /// <param name="exportSha256">The solution's export's SHA-256: the manifest's, or the one machines made from the files; empty when there is none.</param>
    /// <param name="compare">The caps <c>compare</c> ran under; null when it never ran.</param>
    /// <param name="kernel">The caps <c>kernel</c> ran under; null when it never ran.</param>
    /// <returns>The re-check, its recipe there whenever the inputs are; the certificate's state nulls it where the contract says.</returns>
    public static ProofCertificateRecheckData Of(ProofReplayLedger ledger, ProofProfileData? profile, string? challengeSha256, string exportSha256, ProofCapsData? compare,
        ProofCapsData? kernel)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var toolchains = Toolchains(profile);
        var recheck = new ProofCertificateRecheckData
        {
            ComparatorConfig = new ProofCertificateComparatorData { ChallengeModule = ProofCompareRun.CHALLENGE_MODULE, SolutionModule = ProofCompareRun.SOLUTION_MODULE },
            NanodaConfig = new ProofCertificateNanodaData { Threads = ProofKernelRun.THREADS, Extensions = ["Nat", "String"] },
            Toolchains = toolchains
        };

        if (profile is null || challengeSha256 is null || exportSha256.Length == 0)
            return recheck;

        recheck.Recipe = Steps(ledger.Data.Inputs, toolchains, challengeSha256, exportSha256, compare, kernel);
        return recheck;
    }

    /// <summary>The steps of a reader's recipe.</summary>
    /// <param name="inputs">The run's inputs: the manifest, the challenge and the options.</param>
    /// <param name="toolchains">The toolchains the certificate names, the revision's before the pinned one.</param>
    /// <param name="challengeSha256">The challenge's export's SHA-256.</param>
    /// <param name="exportSha256">The solution's export's SHA-256: the manifest's, or the one machines made from the files.</param>
    /// <param name="compare">The caps <c>compare</c> ran under; null when it never ran.</param>
    /// <param name="kernel">The caps <c>kernel</c> ran under; null when it never ran.</param>
    /// <returns>The steps; null when the manifest holds neither form.</returns>
    public static List<ProofCertificateRecipeStepData>? Steps(ProofReplayInputsData inputs, IReadOnlyList<ProofCertificateArchiveData> toolchains, string challengeSha256,
        string exportSha256, ProofCapsData? compare, ProofCapsData? kernel)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(toolchains);

        var manifest = inputs.Manifest;
        if (manifest.Export is null && manifest.Compiled is null)
            return null;

        var revision = manifest.Lean;
        var pinned = ProofProfilePins.LEAN_VERSION;
        var policy = ProofConfirmPolicy.Of(inputs.Options.PermittedAxioms, inputs.Options.AllowNative);
        var names = ProofCompiledExport.Targets(manifest.Theorems, policy);

        var recipe = new List<ProofCertificateRecipeStepData>();
        foreach (var lean in toolchains.Select(toolchain => toolchain.Lean).Distinct(StringComparer.Ordinal))
            recipe.AddRange(Fetch(lean, toolchains.Where(toolchain => toolchain.Lean == lean)));

        recipe.AddRange(ProofReplayRecipeSolution.Blob(manifest, exportSha256));
        recipe.AddRange(Mathlib(revision, manifest.Mathlib));
        recipe.AddRange(ProofReplayRecipeSolution.Made(manifest, revision, exportSha256, names));
        recipe.AddRange(Challenge(inputs.Challenge, revision, challengeSha256, names));

        recipe.Add(Write(ProofCompareRun.CONFIG, ProofCompareRun.Configuration(manifest.Theorems, policy)));
        recipe.Add(Write(NANODA_FILE, ProofKernelRun.Configuration(SOLUTION_FILE, policy)));
        recipe.AddRange(Kernels(pinned, challengeSha256, exportSha256, compare, kernel));
        return recipe;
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

    /// <summary>One toolchain: its folder, then on each platform its archive fetched, held to its digest and unpacked into the folder.</summary>
    private static IEnumerable<ProofCertificateRecipeStepData> Fetch(string lean, IEnumerable<ProofCertificateArchiveData> archives)
    {
        var folder = Folder(lean);
        yield return Tool("mkdir", [folder]);
        foreach (var archive in archives)
        {
            var file = archive.Url[(archive.Url.LastIndexOf('/') + 1)..];
            var platform = new List<string> { archive.Platform };
            var fetch = Tool("curl", ["-fsSL", "--retry", "3", "-o", file, archive.Url]);
            fetch.Platforms = platform;
            yield return fetch;
            yield return CheckOn(archive.Platform, [File(file, archive.Sha256)]);

            var unpack = Tool("tar", ["-x", "-f", file, "-C", folder, "--strip-components=1"], [archive.Sha256]);
            unpack.Platforms = [.. platform];
            yield return unpack;
        }
    }

    /// <summary>Mathlib at the revision in a repository of its own, and its official cache by the revision's own <c>lake</c>.</summary>
    private static IEnumerable<ProofCertificateRecipeStepData> Mathlib(string revision, string commit)
    {
        yield return Tool("git", ["init", "-q", MATHLIB_FOLDER]);
        yield return Tool("git", ["-C", MATHLIB_FOLDER, "fetch", "-q", "--depth", "1", MATHLIB, commit]);
        yield return Tool("git", ["-C", MATHLIB_FOLDER, "checkout", "-q", "FETCH_HEAD"]);
        yield return Toolchain(revision, "lake", MATHLIB_FOLDER, ["exe", "cache", "get"]);
    }

    /// <summary>
    /// The challenge: each module written under its name and held to its digest, elaborated in order, the last exported
    /// into <c>challenge.ndjson</c> and held to the certificate's digest.
    /// </summary>
    private static IEnumerable<ProofCertificateRecipeStepData> Challenge(ProofChallengeData challenge, string revision, string challengeSha256, IReadOnlyList<string> names)
    {
        var folders = challenge.Modules.Select(module => Path(module.Name)).Where(path => path.Contains('/')).Select(path => $"{CHALLENGE_FOLDER}/{path[..path.LastIndexOf('/')]}");
        yield return Tool("mkdir", ["-p", CHALLENGE_FOLDER, .. folders.Distinct(StringComparer.Ordinal)]);
        foreach (var module in challenge.Modules)
            yield return Write($"{CHALLENGE_FOLDER}/{Path(module.Name)}.lean", module.Text);

        foreach (var check in Checks([.. challenge.Modules.Select(module => File($"{CHALLENGE_FOLDER}/{Path(module.Name)}.lean", module.Sha256))]))
            yield return check;

        foreach (var module in challenge.Modules)
        {
            var arguments = new List<string> { "-d", $"../{MATHLIB_FOLDER}", "env", "lean" };
            foreach (var option in challenge.Options)
                arguments.AddRange(["-D", $"{option.Name}={option.Value}"]);

            if (challenge.ThreadStackKb is { } stack)
                arguments.Add("--tstack=" + stack.ToString(CultureInfo.InvariantCulture));

            arguments.AddRange(["-o", Path(module.Name) + ".olean", Path(module.Name) + ".lean"]);
            yield return Searching(Toolchain(revision, "lake", CHALLENGE_FOLDER, arguments, [module.Sha256]));
        }

        var export = Searching(Toolchain(revision, "lake", CHALLENGE_FOLDER, ["-d", $"../{MATHLIB_FOLDER}", "env", "leanexport", challenge.Modules[^1].Name, "--", .. names],
            challenge.Modules.Select(module => module.Sha256)));
        export.Output = $"../{CHALLENGE_FILE}";
        yield return export;

        foreach (var check in Checks([File(CHALLENGE_FILE, challengeSha256)]))
            yield return check;
    }

    /// <summary>The comparator of the pinned toolchain, in Lake's own sandbox on Linux and without one elsewhere; then nanoda.</summary>
    private static IEnumerable<ProofCertificateRecipeStepData> Kernels(string pinned, string challengeSha256, string exportSha256, ProofCapsData? compare, ProofCapsData? kernel)
    {
        List<string> arguments = ["comparator", "--config", ProofCompareRun.CONFIG, "--challenge-from-export", CHALLENGE_FILE, "--solution-from-export", SOLUTION_FILE];
        foreach (var (platforms, flags) in new (List<string>, List<string>)[] { ([ProofDocumentWords.LINUX_X64], []), ([ProofDocumentWords.WIN_X64, ProofDocumentWords.OSX_ARM64], [NO_SANDBOX]) })
        {
            var comparator = Toolchain(pinned, "lake", null, [.. arguments, .. flags], [challengeSha256, exportSha256]);
            comparator.Platforms = platforms;
            comparator.Verification = ProofResultWords.COMPARE;
            Resources(comparator, 1, compare);
            yield return comparator;
        }

        var nanoda = Toolchain(pinned, ProofKernelRun.PROGRAM, null, [NANODA_FILE], [exportSha256]);
        nanoda.Version = ProofKernelRun.VERSION;
        nanoda.Verification = ProofResultWords.KERNEL;
        Resources(nanoda, ProofKernelRun.THREADS, kernel);
        yield return nanoda;
    }

    /// <summary>A step of a toolchain's that reads modules: its own folder on the search path, after Mathlib's that <c>lake env</c> puts first.</summary>
    internal static ProofCertificateRecipeStepData Searching(ProofCertificateRecipeStepData step)
    {
        step.Environment = [Variable("LEAN_PATH", ".")];
        return step;
    }

    private static void Resources(ProofCertificateRecipeStepData step, int threads, ProofCapsData? caps)
    {
        step.Threads = threads;
        step.MemoryBytes = caps?.MemoryBytes ?? 0;
        step.WallSeconds = caps?.WallSeconds ?? 0;
    }

    /// <summary>A module's file below a folder of modules, without its ending: its name's parts as folders.</summary>
    private static string Path(string module)
    {
        return module.Replace('.', '/');
    }

    #endregion
}
