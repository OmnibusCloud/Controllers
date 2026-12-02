using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The inputs of a certificate: the form, the manifest's digest, the export (in the compiled form the
/// one two machines made from the files) and the compiled files.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateInputsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateInputsData other)
            return false;

        return Form.Is(other.Form)
               && ManifestSha256.Is(other.ManifestSha256)
               && Export.Check(other.Export)
               && Compiled.Check(other.Compiled);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateInputsData Clone()
    {
        return new ProofCertificateInputsData
        {
            Form = Form,
            ManifestSha256 = ManifestSha256,
            Export = Export?.Clone(),
            Compiled = Compiled?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>form</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Form { get; set; } = "";

    /// <summary><c>manifest_sha256</c>.</summary>
    [MemoryPackOrder(1)]
    public string ManifestSha256 { get; set; } = "";

    /// <summary><c>export</c>; null in the compiled form when its export did not complete.</summary>
    [MemoryPackOrder(2)]
    public ProofCertificateExportData? Export { get; set; }

    /// <summary><c>compiled</c>; null in the export form.</summary>
    [MemoryPackOrder(3)]
    public ProofCertificateCompiledData? Compiled { get; set; }

    #endregion
}
