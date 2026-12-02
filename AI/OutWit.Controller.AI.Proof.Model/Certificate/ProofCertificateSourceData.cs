using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Manifest;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// Source provenance: the project, its URL, commit and sources as the submitter declared them, never
/// checked (nothing is built).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateSourceData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateSourceData other)
            return false;

        return Result.Is(other.Result)
               && Project.Check(other.Project)
               && SourcesSha256.Is(other.SourcesSha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateSourceData Clone()
    {
        return new ProofCertificateSourceData
        {
            Result = Result,
            Project = Project.Clone(),
            SourcesSha256 = SourcesSha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>result</c>: <c>declared</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Result { get; set; } = "";

    /// <summary><c>project</c>.</summary>
    [MemoryPackOrder(1)]
    public ProofReplayManifestProjectData Project { get; set; } = new();

    /// <summary><c>sources_sha256</c>; null when none was given.</summary>
    [MemoryPackOrder(2)]
    public string? SourcesSha256 { get; set; }

    #endregion
}
