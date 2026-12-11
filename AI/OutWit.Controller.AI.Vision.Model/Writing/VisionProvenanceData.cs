using OutWit.Common.Abstract;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// The provenance of a run (<c>vision-provenance/1</c>): the versions the server loaded, the Blender
/// version strings and the EXR readers the results named (sets: one value of each expected), the
/// template's and the manifest's SHA-256, the frame range, the options and the Render options as
/// resolved, and the schemas of every document. A host-side value: it never travels.
/// </summary>
public sealed class VisionProvenanceData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionProvenanceData other)
            return false;

        return Versions.Is(other.Versions)
               && BlenderVersions.Is(other.BlenderVersions)
               && Readers.Is(other.Readers)
               && TemplateSha256.Is(other.TemplateSha256)
               && ManifestSha256.Is(other.ManifestSha256)
               && FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && Options.Is(other.Options, tolerance)
               && RenderOptions.Is(other.RenderOptions)
               && Schemas.Is(other.Schemas);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionProvenanceData Clone()
    {
        return new VisionProvenanceData
        {
            Versions = Versions.Clone(),
            BlenderVersions = [.. BlenderVersions],
            Readers = [.. Readers],
            TemplateSha256 = TemplateSha256,
            ManifestSha256 = ManifestSha256,
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            Options = Options.Clone(),
            RenderOptions = (RenderOptionsData)RenderOptions.Clone(),
            Schemas = [.. Schemas]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>versions</c> and <c>blender.asset_release</c>: what the server loaded.</summary>
    public VisionLedgerVersionsData Versions { get; init; } = new();

    /// <summary><c>blender.versions</c>: the Blender version strings the results named, ordinal order, each once.</summary>
    public List<string> BlenderVersions { get; init; } = [];

    /// <summary><c>readers</c>: the EXR readers the results named, ordinal order, each once.</summary>
    public List<string> Readers { get; init; } = [];

    /// <summary><c>template_sha256</c>.</summary>
    public string TemplateSha256 { get; init; } = "";

    /// <summary><c>manifest_sha256</c>.</summary>
    public string ManifestSha256 { get; init; } = "";

    /// <summary><c>frames.first</c>.</summary>
    public int FirstFrame { get; init; }

    /// <summary><c>frames.last</c>.</summary>
    public int LastFrame { get; init; }

    /// <summary><c>options</c>: the options as the run used them.</summary>
    public VisionOptionsData Options { get; init; } = new();

    /// <summary><c>render_options</c>: the Render options the run sent.</summary>
    public RenderOptionsData RenderOptions { get; init; } = new();

    /// <summary><c>schemas</c>: every document's schema, as <see cref="VisionDocumentWords.SCHEMAS"/> lists them.</summary>
    public List<string> Schemas { get; init; } = [];

    #endregion
}
