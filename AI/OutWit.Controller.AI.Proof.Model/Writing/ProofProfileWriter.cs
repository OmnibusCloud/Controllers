using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Profile;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes a profile (<c>proof-profile/1</c>, <c>docs/proof-profile.schema.json</c>): a trusted
/// environment for a Mathlib revision. Its identity is the revision's full commit, the toolchain's
/// version and archive digests, and the environment's manifest digest; its id is a label for
/// people. The archives are written by platform in the platforms' order, and the digests of the
/// environment by kind in the kinds' order; a platform or a kind the profile does not hold is left
/// out.
/// </summary>
public static class ProofProfileWriter
{
    #region Functions

    /// <summary>Writes the profile.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="profile">The profile.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static void Write(Stream stream, ProofProfileData profile)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(profile);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.PROFILE);
        writer.WriteString("id", profile.Id);

        writer.WriteStartObject("lean");
        writer.WriteString("version", profile.Lean.Version);
        writer.WriteString("githash", profile.Lean.Githash);
        writer.WriteStartObject("archives");
        foreach (var platform in ProofDocumentWords.PLATFORMS)
        {
            var archive = profile.Lean.Archives.FirstOrDefault(archive => archive.Platform == platform);
            if (archive is null)
                continue;

            writer.WriteStartObject(platform);
            writer.WriteString("url", archive.Url);
            writer.WriteString("sha256", archive.Sha256);
            writer.WriteNumber("bytes", archive.Bytes);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.WriteEndObject();

        writer.WriteStartObject("mathlib");
        writer.WriteString("commit", profile.Mathlib.Commit);
        ProofJsonOut.Text(writer, "tag", profile.Mathlib.Tag);
        writer.WriteEndObject();

        WriteCache(writer, profile.Cache);
        WriteAsset(writer, profile.Asset);

        writer.WriteStartObject("environment");
        writer.WriteNumber("files", profile.Environment.Files);
        writer.WriteNumber("bytes", profile.Environment.Bytes);
        writer.WriteString("manifest_sha256", profile.Environment.ManifestSha256);
        writer.WriteStartObject("by_kind");
        foreach (var kind in ProofDocumentWords.KINDS)
        {
            var digest = profile.Environment.ByKind.FirstOrDefault(entry => entry.Kind == kind);
            if (digest is not null)
                writer.WriteString(kind, digest.Sha256);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();

        writer.WriteNumber("machines_agreed", profile.MachinesAgreed);
        writer.WriteBoolean("reproduced_from_source", profile.ReproducedFromSource);
        writer.WriteEndObject();
    }

    #endregion

    #region Tools

    private static void WriteCache(Utf8JsonWriter writer, ProofProfileCacheData cache)
    {
        writer.WriteStartObject("cache");
        writer.WriteString("endpoint", cache.Endpoint);
        writer.WriteString("container", cache.Container);
        writer.WriteNumber("files", cache.Files);
        writer.WriteNumber("bytes", cache.Bytes);
        writer.WriteStartArray("ltar");
        foreach (var file in cache.Ltar)
        {
            writer.WriteStartObject();
            writer.WriteString("key", file.Key);
            writer.WriteString("sha256", file.Sha256);
            writer.WriteNumber("bytes", file.Bytes);
            writer.WriteEndObject();

            if (writer.BytesPending >= ProofJsonOut.FLUSH_BYTES)
                writer.Flush();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteAsset(Utf8JsonWriter writer, ProofProfileAssetData? asset)
    {
        if (asset is null)
        {
            writer.WriteNull("asset");
            return;
        }

        writer.WriteStartObject("asset");
        writer.WriteString("url", asset.Url);
        writer.WriteString("sha256", asset.Sha256);
        writer.WriteNumber("bytes", asset.Bytes);
        writer.WriteEndObject();
    }

    #endregion
}
