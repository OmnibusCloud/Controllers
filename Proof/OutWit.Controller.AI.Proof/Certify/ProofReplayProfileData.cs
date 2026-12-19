using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The revision's profile once two machines agreed on it: the document as every later package names it (the
/// controller's form, by its blob), and <c>proof-profile/1</c> as the server wrote it, a blob of its own.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofReplayProfileData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayProfileData other)
            return false;

        return Reference.Check(other.Reference)
               && DocumentBlobId.Is(other.DocumentBlobId)
               && DocumentSha256.Is(other.DocumentSha256)
               && DocumentBytes.Is(other.DocumentBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayProfileData Clone()
    {
        return new ProofReplayProfileData
        {
            Reference = Reference.Clone(),
            DocumentBlobId = DocumentBlobId,
            DocumentSha256 = DocumentSha256,
            DocumentBytes = DocumentBytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The profile's document as the packages name it.</summary>
    [MemoryPackOrder(0)]
    public ProofProfileRefData Reference { get; set; } = new();

    /// <summary>The blob of <c>proof-profile/1</c>.</summary>
    [MemoryPackOrder(1)]
    public Guid DocumentBlobId { get; set; }

    /// <summary>Its SHA-256.</summary>
    [MemoryPackOrder(2)]
    public string DocumentSha256 { get; set; } = "";

    /// <summary>Its size.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long DocumentBytes { get; set; }

    #endregion
}
