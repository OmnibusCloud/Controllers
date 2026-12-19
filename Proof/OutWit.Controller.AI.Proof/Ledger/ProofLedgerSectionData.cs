using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// One fan-out in the run's ledger: what it sent, what came back, what the server made of that, and the blob with
/// its records.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofLedgerSectionData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofLedgerSectionData other)
            return false;

        return Word.Is(other.Word)
               && Packages.Is(other.Packages)
               && Entries.Is(other.Entries)
               && Results.Is(other.Results)
               && Bound.Is(other.Bound)
               && Complete.Is(other.Complete)
               && Unanswered.Is(other.Unanswered)
               && Rows.Is(other.Rows)
               && Answered.Is(other.Answered)
               && Faulted.Is(other.Faulted)
               && Rejected.Is(other.Rejected)
               && Faults.Is(other.Faults)
               && Failures.Is(other.Failures)
               && SentBytes.Is(other.SentBytes)
               && ReturnedBytes.Is(other.ReturnedBytes)
               && ExportedBytes.Is(other.ExportedBytes)
               && FetchedBytes.Is(other.FetchedBytes)
               && BlobId.Is(other.BlobId)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofLedgerSectionData Clone()
    {
        return new ProofLedgerSectionData
        {
            Word = Word,
            Packages = Packages,
            Entries = Entries,
            Results = Results,
            Bound = Bound,
            Complete = Complete,
            Unanswered = Unanswered,
            Rows = Rows,
            Answered = Answered,
            Faulted = Faulted,
            Rejected = [.. Rejected.Select(item => item.Clone())],
            Faults = [.. Faults.Select(item => item.Clone())],
            Failures = [.. Failures.Select(item => item.Clone())],
            SentBytes = SentBytes,
            ReturnedBytes = ReturnedBytes,
            ExportedBytes = ExportedBytes,
            FetchedBytes = FetchedBytes,
            BlobId = BlobId,
            Sha256 = Sha256,
            Bytes = Bytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The fan-out's word.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Word { get; set; } = "";

    /// <summary>The packages sent.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Packages { get; set; }

    /// <summary>The entries of those packages.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Entries { get; set; }

    /// <summary>The results that came back, taken or not.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Results { get; set; }

    /// <summary>Of those, the ones the platform said the package of.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Bound { get; set; }

    /// <summary>The packages with as many taken answers as were asked for, or more.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public int Complete { get; set; }

    /// <summary>The packages without a taken answer.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int Unanswered { get; set; }

    /// <summary>The rows of the taken answers.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int Rows { get; set; }

    /// <summary>The entries with an answer: a row whose program came to its end.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int Answered { get; set; }

    /// <summary>The packages two results or more said a node could not work on, and none was an answer.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public int Faulted { get; set; }

    /// <summary>The results refused, by why.</summary>
    [MemoryPackOrder(10)]
    public List<ProofCountData> Rejected { get; set; } = [];

    /// <summary>The packages a node said it could not work on, by its fault.</summary>
    [MemoryPackOrder(11)]
    public List<ProofCountData> Faults { get; set; } = [];

    /// <summary>The rows whose program did not come to its end, by how it ended.</summary>
    [MemoryPackOrder(12)]
    public List<ProofCountData> Failures { get; set; } = [];

    /// <summary>The bytes of the packages, each as often as a result came back for it.</summary>
    [ToString]
    [MemoryPackOrder(13)]
    public long SentBytes { get; set; }

    /// <summary>The bytes of the taken results.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public long ReturnedBytes { get; set; }

    /// <summary>The bytes of the exports the taken rows name, as they travelled.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    public long ExportedBytes { get; set; }

    /// <summary>The bytes of the exports the confirming machines had to fetch for the taken results, as they travelled.</summary>
    [ToString]
    [MemoryPackOrder(16)]
    public long FetchedBytes { get; set; }

    /// <summary>The blob with the records, in the order of their index.</summary>
    [ToString]
    [MemoryPackOrder(17)]
    public Guid BlobId { get; set; }

    /// <summary>SHA-256 of that blob.</summary>
    [ToString]
    [MemoryPackOrder(18)]
    public string Sha256 { get; set; } = "";

    /// <summary>Its size.</summary>
    [ToString]
    [MemoryPackOrder(19)]
    public long Bytes { get; set; }

    #endregion
}
