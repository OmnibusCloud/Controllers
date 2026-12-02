using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Profile;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes the provenance of a run (<c>proof-provenance/1</c>, <c>docs/proof-provenance.schema.json</c>):
/// the controller's and the model's versions, the profile (a <c>check</c>: the pinned one with its
/// asset; a <c>replay</c>: the revision's, as its certificate states it), the toolchain and the
/// official archives' digests by platform, the kernels, the options as resolved, the inputs by
/// their digests, and the sandbox words the copies used. Nothing is said of the machines that ran it.
/// </summary>
public static class ProofProvenanceWriter
{
    #region Functions

    /// <summary>Writes the provenance of a <c>check</c> run.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="provenance">What the run ran with.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="profile">The pinned <c>check</c> profile.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofDocumentException">The profile has no asset, or the set's digest is not one: nothing was written.</exception>
    public static void WriteCheck(Stream stream, ProofProvenanceData provenance, ProofCheckOptionsData options, ProofProfileData profile)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(profile);

        var problems = new List<string>();
        if (profile.Asset is null)
            problems.Add("profile: the check profile has no asset");

        if (!IsDigest(provenance.BytesReadSha256))
            problems.Add("inputs.bytes_read_sha256 is not 64 lower-case hexadecimal digits");

        if (problems.Count > 0)
            throw new ProofDocumentException(problems);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.PROVENANCE);
        writer.WriteString("controller", provenance.Controller);
        writer.WriteString("model", provenance.Model);

        writer.WriteStartObject("profile");
        writer.WriteString("id", profile.Id);
        writer.WriteString("lean", profile.Lean.Version);
        writer.WriteString("mathlib", profile.Mathlib.Commit);
        writer.WriteString("asset_sha256", profile.Asset!.Sha256);
        writer.WriteNumber("asset_bytes", profile.Asset.Bytes);
        writer.WriteString("manifest_sha256", profile.Environment.ManifestSha256);
        writer.WriteBoolean("reproduced_from_source", profile.ReproducedFromSource);
        writer.WriteEndObject();

        WriteToolchain(writer, profile.Lean.Version, profile.Lean.Archives);
        WriteKernels(writer, provenance.Kernels);
        ProofJsonOut.Options(writer, "options", options);

        writer.WriteStartObject("inputs");
        writer.WriteNumber("bytes_read", provenance.BytesRead);
        writer.WriteString("bytes_read_sha256", provenance.BytesReadSha256);
        writer.WriteNumber("rows", provenance.Rows);
        writer.WriteEndObject();

        WriteSandboxes(writer, provenance.Sandboxes);
        writer.WriteEndObject();
    }

    /// <summary>Writes the provenance of a <c>replay</c>.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="provenance">What the run ran with.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="certificate">The run's certificate, as it was written: its profile and toolchain.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofDocumentException">An input of a <c>replay</c> is missing: nothing was written.</exception>
    public static void WriteReplay(Stream stream, ProofProvenanceData provenance, ProofReplayOptionsData options, ProofCertificateData certificate)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(certificate);

        var inputs = new[] { ("manifest", provenance.Manifest), ("challenge", provenance.Challenge), ("project", provenance.Project) };
        var problems = inputs.Where(input => input.Item2 is null || !IsDigest(input.Item2.Sha256)).Select(input => $"inputs.{input.Item1} has no SHA-256").ToList();
        if (problems.Count > 0)
            throw new ProofDocumentException(problems);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.PROVENANCE);
        writer.WriteString("controller", provenance.Controller);
        writer.WriteString("model", provenance.Model);

        var profile = certificate.Versions.Profile;
        if (profile is null)
        {
            writer.WriteNull("profile");
        }
        else
        {
            writer.WriteStartObject("profile");
            writer.WriteString("id", profile.Id);
            writer.WriteString("manifest_sha256", profile.ManifestSha256);
            writer.WriteNumber("machines_agreed", profile.MachinesAgreed);
            writer.WriteEndObject();
        }

        WriteToolchain(writer, certificate.Versions.Toolchain.Lean, certificate.Versions.Toolchain.Archives);
        WriteKernels(writer, provenance.Kernels);
        ProofJsonOut.Options(writer, "options", options);

        writer.WriteStartObject("inputs");
        foreach (var (name, digest) in inputs)
        {
            writer.WriteStartObject(name);
            writer.WriteString("sha256", digest!.Sha256);
            writer.WriteNumber("bytes", digest.Bytes);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        WriteSandboxes(writer, provenance.Sandboxes);
        writer.WriteEndObject();
    }

    #endregion

    #region Tools

    private static void WriteToolchain(Utf8JsonWriter writer, string lean, IEnumerable<ProofProfileArchiveData> archives)
    {
        writer.WriteStartObject("toolchain");
        writer.WriteString("lean", lean);
        writer.WriteStartObject("archives");
        var list = archives.ToList();
        foreach (var platform in ProofDocumentWords.PLATFORMS)
        {
            var archive = list.FirstOrDefault(archive => archive.Platform == platform);
            if (archive is not null)
                writer.WriteString(platform, archive.Sha256);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteKernels(Utf8JsonWriter writer, IEnumerable<ProofKernelData> kernels)
    {
        writer.WriteStartArray("kernels");
        foreach (var kernel in kernels)
        {
            writer.WriteStartObject();
            writer.WriteString("name", kernel.Name);
            writer.WriteString("version", kernel.Version);
            writer.WriteString("program", kernel.Program);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteSandboxes(Utf8JsonWriter writer, IEnumerable<string> sandboxes)
    {
        var used = sandboxes.ToHashSet(StringComparer.Ordinal);
        ProofJsonOut.Texts(writer, "sandboxes", ProofResultWords.SANDBOXES.Where(used.Contains));
    }

    private static bool IsDigest(string? text)
    {
        return text is { Length: 64 } && text.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    #endregion
}
