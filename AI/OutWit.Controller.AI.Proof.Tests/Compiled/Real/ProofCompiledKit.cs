using System.Text.Json;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// One project of the compiled form as kits.py packed it on the build server: a copy of it (the honest one, or a
/// doctored one), its manifest as a submitter writes it, the archive of its compiled files, the challenge's export
/// made from the project's own challenge module, and the modules a doctored copy's change reaches. It makes the
/// packages a host would send for it.
/// </summary>
internal sealed class ProofCompiledKit
{
    #region Constants

    /// <summary>The honest copy.</summary>
    public const string HONEST = "honest";

    #endregion

    #region Constructors

    private ProofCompiledKit(string folder, string variant, JsonElement manifest, JsonElement facts)
    {
        Folder = Path.Combine(folder, variant);
        Variant = variant;
        var compiled = manifest.GetProperty("compiled");
        Lean = manifest.GetProperty("lean").GetString()!;
        LeanGithash = manifest.GetProperty("lean_githash").GetString()!;
        Mathlib = manifest.GetProperty("mathlib").GetString()!;
        Theorems = [.. manifest.GetProperty("theorems").EnumerateArray().Select(theorem => theorem.GetString()!)];
        ArchiveSha256 = compiled.GetProperty("blob_sha256").GetString()!;
        ArchiveBytes = compiled.GetProperty("blob_bytes").GetInt64();
        SolutionModule = compiled.GetProperty("solution_module").GetString()!;
        Modules = [.. compiled.GetProperty("modules").EnumerateArray().Select(Module)];
        var challenge = facts.GetProperty("challenge");
        ChallengeSha256 = challenge.GetProperty("sha256").GetString()!;
        ChallengeBytes = challenge.GetProperty("bytes").GetInt64();
        Challenge = Path.Combine(folder, "challenge.ndjson.zst");
        var affected = Path.Combine(Folder, "affected.txt");
        Affected = File.Exists(affected) ? [.. File.ReadAllLines(affected).Where(line => line.Length > 0)] : [];
        var what = Path.Combine(Folder, "what.txt");
        What = File.Exists(what) ? File.ReadAllText(what).Trim() : "";
    }

    #endregion

    #region Functions

    /// <summary>A copy of a project, from the folder kits.py wrote.</summary>
    /// <param name="data">The folder of every project.</param>
    /// <param name="name">The project: <c>pfr</c>, <c>carleson</c>, <c>grh</c>.</param>
    /// <param name="variant">The copy.</param>
    /// <returns>The copy.</returns>
    public static ProofCompiledKit Of(string data, string name, string variant = HONEST)
    {
        var folder = Path.Combine(data, name);
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, variant, "manifest.json")));
        using var facts = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "facts.json")));
        return new ProofCompiledKit(folder, variant, manifest.RootElement.Clone(), facts.RootElement.Clone());
    }

    /// <summary>The doctored copies kits.py made of a project.</summary>
    /// <param name="data">The folder of every project.</param>
    /// <param name="name">The project.</param>
    /// <returns>Their names.</returns>
    public static IReadOnlyList<string> Variants(string data, string name)
    {
        var folder = Path.Combine(data, name);
        return Directory.Exists(folder)
            ? [.. Directory.GetDirectories(folder).Select(Path.GetFileName).OfType<string>().Where(variant => variant != HONEST).Order(StringComparer.Ordinal)]
            : [];
    }

    /// <summary>
    /// The package a host sends for the copy, its blobs put into a blob store.
    /// </summary>
    /// <param name="blobs">The store.</param>
    /// <param name="verification"><c>export_compiled</c> or <c>fast</c>.</param>
    /// <param name="profile">The revision's replay profile's document; null: the revision is the check profile's.</param>
    /// <param name="batch">The modules to replay (<c>fast</c>); null: every module.</param>
    /// <param name="caps">The caps; null: the controller's own.</param>
    /// <param name="listed">The modules the package lists; null: the manifest's.</param>
    /// <returns>The package.</returns>
    public async Task<ProofCompiledPackageData> PackageAsync(ProofTestBlobService blobs, string verification, ProofProfileRefData? profile, IReadOnlyList<string>? batch = null,
        ProofCapsData? caps = null, IReadOnlyList<ProofReplayManifestModuleData>? listed = null)
    {
        var entries = listed ?? Modules;
        var modules = Path.Combine(Path.GetTempPath(), $"proof-modules-{Guid.NewGuid():N}.bin");
        ProofPackageWriter.Write(modules, ProofPackageKind.Modules, entries);
        var package = new ProofCompiledPackageData
        {
            Verification = verification,
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Profile = profile,
            Lean = Lean,
            LeanGithash = LeanGithash,
            Mathlib = Mathlib,
            ArchiveBlobId = await blobs.UploadFileAsync(Path.Combine(Folder, "compiled.zip")),
            ArchiveSha256 = ArchiveSha256,
            ArchiveBytes = ArchiveBytes,
            ModulesBlobId = await blobs.UploadFileAsync(modules),
            ModulesSha256 = ProofPackageCodec.HashFile(modules),
            ModulesBytes = new FileInfo(modules).Length,
            ModuleCount = entries.Count,
            SolutionModule = SolutionModule,
            Theorems = [.. Theorems],
            PermittedAxioms = [.. ProofAxioms.STANDARD],
            Caps = caps
        };
        File.Delete(modules);

        if (verification == ProofResultWords.EXPORT_COMPILED)
        {
            package.Challenge = new ProofExportBlobData
            {
                BlobId = await blobs.UploadFileAsync(Challenge), BlobSha256 = ProofPackageCodec.HashFile(Challenge), BlobBytes = new FileInfo(Challenge).Length,
                Sha256 = ChallengeSha256, Bytes = ChallengeBytes
            };
        }
        else
        {
            var names = entries.Select(module => module.Module).ToList();
            package.Batch = [.. (batch ?? names).Select(module => names.IndexOf(module))];
        }

        return package;
    }

    #endregion

    #region Tools

    private static ProofReplayManifestModuleData Module(JsonElement entry)
    {
        return new ProofReplayManifestModuleData
        {
            Module = entry.GetProperty("module").GetString()!,
            Olean = Text(entry, "olean"),
            OleanServer = Text(entry, "olean_server"),
            OleanPrivate = Text(entry, "olean_private"),
            Ir = Text(entry, "ir")
        };
    }

    private static string? Text(JsonElement entry, string name)
    {
        return entry.GetProperty(name).ValueKind == JsonValueKind.String ? entry.GetProperty(name).GetString() : null;
    }

    #endregion

    #region Properties

    /// <summary>The copy's folder.</summary>
    public string Folder { get; }

    /// <summary>The copy: <c>honest</c>, or the name of a doctored one.</summary>
    public string Variant { get; }

    /// <summary>What a doctored copy changed, in words; empty for the honest one.</summary>
    public string What { get; }

    /// <summary>The manifest's Lean version.</summary>
    public string Lean { get; }

    /// <summary>The manifest's Lean build.</summary>
    public string LeanGithash { get; }

    /// <summary>The manifest's Mathlib commit.</summary>
    public string Mathlib { get; }

    /// <summary>The main theorems.</summary>
    public IReadOnlyList<string> Theorems { get; }

    /// <summary>The archive's SHA-256.</summary>
    public string ArchiveSha256 { get; }

    /// <summary>The archive's size.</summary>
    public long ArchiveBytes { get; }

    /// <summary>The solution module.</summary>
    public string SolutionModule { get; }

    /// <summary>The manifest's modules.</summary>
    public IReadOnlyList<ProofReplayManifestModuleData> Modules { get; }

    /// <summary>The challenge's export, packed with zstd.</summary>
    public string Challenge { get; }

    /// <summary>The challenge's export's SHA-256, unpacked.</summary>
    public string ChallengeSha256 { get; }

    /// <summary>Its size, unpacked.</summary>
    public long ChallengeBytes { get; }

    /// <summary>The modules a doctored copy's change reaches; empty for the honest copy.</summary>
    public IReadOnlyList<string> Affected { get; }

    #endregion
}
