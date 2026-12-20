using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The reading of a <c>replay</c>'s manifest (<c>proof-replay-manifest/1</c>, the submitter's declaration) on the
/// host, within its bound: the members its schema lists, each once and of its kind; a Lean version of 4.35.0 or later;
/// the commits; 1 to 64 main theorems, each a name once; exactly one of <c>export</c> and <c>compiled</c>, as
/// <c>form</c> says, with the blob's digest and size, and for the compiled form 1 to 20,000 modules, each name once,
/// and a solution module that is one of them. Every rule broken is one fixed sentence.
/// </summary>
internal static partial class ProofReplayManifestReader
{
    #region Constants

    /// <summary>The most bytes of a manifest: 20,000 modules with four digests each take some 7 MB.</summary>
    public const int MAX_BYTES = 16 << 20;

    /// <summary>The sentence of a manifest that is no JSON object.</summary>
    public const string NOT_JSON = "The manifest is not one JSON object of proof-replay-manifest/1 within 16 MiB.";

    private const int DEPTH = 8;

    private static readonly string[] MEMBERS = ["schema", "form", "lean", "lean_githash", "mathlib", "project", "theorems", "export", "compiled", "sources"];

    private static readonly string[] PROJECT = ["name", "url", "commit"];

    private static readonly string[] EXPORT = ["blob_sha256", "blob_bytes", "compression", "sha256", "bytes", "command"];

    private static readonly string[] COMPILED = ["blob_sha256", "blob_bytes", "archive", "modules", "solution_module"];

    private static readonly string[] MODULE = ["module", "olean", "olean_server", "olean_private", "ir"];

    private static readonly string[] SOURCES = ["sha256", "bytes"];

    #endregion

    #region Functions

    /// <summary>
    /// Reads a manifest.
    /// </summary>
    /// <param name="bytes">The manifest's bytes, at most <see cref="MAX_BYTES"/>.</param>
    /// <param name="problems">Takes a fixed sentence for each rule the manifest breaks.</param>
    /// <returns>The manifest; null when it breaks a rule.</returns>
    public static ProofReplayManifestData? Read(ReadOnlyMemory<byte> bytes, List<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        using var document = bytes.Length <= MAX_BYTES ? ProofReplayJson.Parse(bytes, DEPTH) : null;
        if (document is null)
        {
            problems.Add(NOT_JSON);
            return null;
        }

        var json = new ProofReplayJson(problems);
        var members = json.Members(document.RootElement, "the manifest", MEMBERS);
        if (members is null)
            return null;

        json.Text(members, "schema", schema => schema == ProofDocumentWords.REPLAY_MANIFEST, $"'schema' must be {ProofDocumentWords.REPLAY_MANIFEST}");
        var form = json.Text(members, "form", word => word is ProofRunWords.EXPORT or ProofRunWords.COMPILED, "'form' must be export or compiled");
        var manifest = new ProofReplayManifestData
        {
            Form = form ?? "",
            Lean = json.Text(members, "lean", IsLeanVersion, "'lean' must be a Lean version of 4.35.0 or later") ?? "",
            LeanGithash = json.Text(members, "lean_githash", IsCommit, "'lean_githash' must be a commit: 40 lower-case hexadecimal digits") ?? "",
            Mathlib = json.Text(members, "mathlib", IsCommit, "'mathlib' must be a commit: 40 lower-case hexadecimal digits") ?? "",
            Theorems = json.Texts(members, "theorems", 1, 64, IsTheorem, "'theorems' must be 1 to 64 names, each once: parts of text joined by dots, at most 1,000 bytes") ?? []
        };

        if (members.TryGetValue("project", out var project) && json.Members(project, "'project'", PROJECT) is { } declared)
        {
            manifest.Project = new ProofReplayManifestProjectData
            {
                Name = json.Text(declared, "name", null, "'project.name' must be a text") ?? "",
                Url = json.Text(declared, "url", null, "'project.url' must be a text") ?? "",
                Commit = json.Text(declared, "commit", null, "'project.commit' must be a text") ?? ""
            };
        }
        else if (!members.ContainsKey("project"))
        {
            json.Add("'project' must be an object of name, url and commit");
        }

        var export = !ProofReplayJson.IsNull(members, "export");
        var compiled = !ProofReplayJson.IsNull(members, "compiled");
        if (form == ProofRunWords.EXPORT && (!export || compiled))
            json.Add("The export form gives 'export' and no 'compiled'");

        if (form == ProofRunWords.COMPILED && (!compiled || export))
            json.Add("The compiled form gives 'compiled' and no 'export'");

        if (form == ProofRunWords.EXPORT && export)
            manifest.Export = Export(json, members["export"]);

        if (form == ProofRunWords.COMPILED && compiled)
            manifest.Compiled = Compiled(json, members["compiled"]);

        if (!ProofReplayJson.IsNull(members, "sources") && json.Members(members["sources"], "'sources'", SOURCES) is { } sources)
        {
            manifest.Sources = new ProofReplayManifestSourcesData
            {
                Sha256 = json.Text(sources, "sha256", ProofPackageCodec.IsDigest, "'sources.sha256' must be a SHA-256") ?? "",
                Bytes = json.Number(sources, "bytes", 0, long.MaxValue, "'sources.bytes' must be a whole number of 0 or more") ?? 0
            };
        }

        return json.Holds ? manifest : null;
    }

    /// <summary>Whether a text is a Lean version a replay takes: 4.35.0 or later, <c>-rcN</c> allowed.</summary>
    /// <param name="version">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsLeanVersion(string version)
    {
        var match = VersionPattern().Match(version);
        if (!match.Success)
            return false;

        var least = new Version(ProofDocumentWords.LEAN_MIN);
        return new Version(int.Parse(match.Groups[1].ValueSpan, provider: System.Globalization.CultureInfo.InvariantCulture), int.Parse(match.Groups[2].ValueSpan, provider: System.Globalization.CultureInfo.InvariantCulture))
               >= new Version(least.Major, least.Minor);
    }

    /// <summary>Whether a text is a commit: 40 lower-case hexadecimal digits.</summary>
    /// <param name="commit">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsCommit(string commit)
    {
        return CommitPattern().IsMatch(commit);
    }

    /// <summary>Whether a text is a main theorem's name as a manifest gives it: a name whose parts are text, none a number.</summary>
    /// <param name="name">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsTheorem(string name)
    {
        return ProofCompiledRules.IsName(name) && name.Split('.').All(part => !part.All(char.IsAsciiDigit));
    }

    #endregion

    #region Tools

    private static ProofReplayManifestExportData? Export(ProofReplayJson json, JsonElement element)
    {
        if (json.Members(element, "'export'", EXPORT) is not { } members)
            return null;

        return new ProofReplayManifestExportData
        {
            BlobSha256 = json.Text(members, "blob_sha256", ProofPackageCodec.IsDigest, "'export.blob_sha256' must be a SHA-256") ?? "",
            BlobBytes = json.Number(members, "blob_bytes", 1, long.MaxValue, "'export.blob_bytes' must be a whole number of 1 or more") ?? 0,
            Compression = json.Text(members, "compression", word => word is ProofRunWords.ZSTD or ProofRunWords.NONE, "'export.compression' must be zstd or none") ?? "",
            Sha256 = json.Text(members, "sha256", ProofPackageCodec.IsDigest, "'export.sha256' must be a SHA-256") ?? "",
            Bytes = json.Number(members, "bytes", 1, ProofInputLimits.COMPILED_BYTES, "'export.bytes' must be a whole number from 1 to 16 GiB") ?? 0,
            Command = json.Text(members, "command", null, "'export.command' must be a text") ?? ""
        };
    }

    private static ProofReplayManifestCompiledData? Compiled(ProofReplayJson json, JsonElement element)
    {
        if (json.Members(element, "'compiled'", COMPILED) is not { } members)
            return null;

        var compiled = new ProofReplayManifestCompiledData
        {
            BlobSha256 = json.Text(members, "blob_sha256", ProofPackageCodec.IsDigest, "'compiled.blob_sha256' must be a SHA-256") ?? "",
            BlobBytes = json.Number(members, "blob_bytes", 1, ProofInputLimits.COMPILED_BYTES, "'compiled.blob_bytes' must be a whole number from 1 to 16 GiB") ?? 0,
            Archive = json.Text(members, "archive", word => word == ProofDocumentWords.ZIP, "'compiled.archive' must be zip") ?? "",
            SolutionModule = json.Text(members, "solution_module", ProofCompiledRules.IsName, "'compiled.solution_module' must be a module's name") ?? ""
        };

        if (!members.TryGetValue("modules", out var modules) || modules.ValueKind != JsonValueKind.Array || modules.GetArrayLength() is < 1 or > ProofInputLimits.COMPILED_MODULES)
        {
            json.Add("'compiled.modules' must be 1 to 20,000 modules");
            return compiled;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in modules.EnumerateArray())
        {
            if (json.Members(item, "a module of 'compiled.modules'", MODULE) is not { } module)
                return compiled;

            var name = json.Text(module, "module", ProofCompiledRules.IsName, "a module of 'compiled.modules' has no module's name");
            if (name is null)
                return compiled;

            if (!names.Add(name))
            {
                json.Add("'compiled.modules' names a module twice");
                return compiled;
            }

            var entry = new ProofReplayManifestModuleData { Module = name };
            foreach (var kind in MODULE.Skip(1))
            {
                if (!module.TryGetValue(kind, out var digest) || !(digest.ValueKind == JsonValueKind.Null || (digest.ValueKind == JsonValueKind.String && ProofPackageCodec.IsDigest(digest.GetString()))))
                {
                    json.Add("a module of 'compiled.modules' gives a file that is neither a SHA-256 nor null");
                    return compiled;
                }
            }

            entry.Olean = Digest(module["olean"]);
            entry.OleanServer = Digest(module["olean_server"]);
            entry.OleanPrivate = Digest(module["olean_private"]);
            entry.Ir = Digest(module["ir"]);
            compiled.Modules.Add(entry);
        }

        // The solution module is the one the export is made from: one the manifest lists.
        if (compiled.SolutionModule.Length > 0 && !names.Contains(compiled.SolutionModule))
            json.Add("'compiled.solution_module' is none of the manifest's modules");

        return compiled;
    }

    private static string? Digest(JsonElement element)
    {
        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }

    [GeneratedRegex("^([0-9]+)\\.([0-9]+)\\.[0-9]+(-rc[0-9]+)?$")]
    private static partial Regex VersionPattern();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex CommitPattern();

    #endregion
}
