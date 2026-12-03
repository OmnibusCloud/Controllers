using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// One document of a settled run: its word, its blob and that blob's digest and size.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofLedgerDocumentData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofLedgerDocumentData other)
            return false;

        return Word.Is(other.Word)
               && BlobId.Is(other.BlobId)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofLedgerDocumentData Clone()
    {
        return new ProofLedgerDocumentData
        {
            Word = Word,
            BlobId = BlobId,
            Sha256 = Sha256,
            Bytes = Bytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The document's word: <c>results</c>, <c>report</c>, <c>integrity</c> or <c>provenance</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Word { get; set; } = "";

    /// <summary>The blob.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public Guid BlobId { get; set; }

    /// <summary>SHA-256 of its bytes.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Sha256 { get; set; } = "";

    /// <summary>Its size.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long Bytes { get; set; }

    #endregion
}
