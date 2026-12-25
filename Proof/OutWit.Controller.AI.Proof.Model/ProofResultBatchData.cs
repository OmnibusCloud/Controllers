using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Wire;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What one <c>check</c> node activity returns: a reference to a blob that holds a row of every item of
/// the package (<see cref="ProofResultData"/> for an item's), in the controller's package format, never
/// the rows themselves; every export the node made is a blob of its own, which its row names and this
/// reference too, since the platform keeps and carries the blobs a reference names and does not look
/// inside one for more; and what the batch cost the node: its degree, the processes a cap ended, the
/// pooled processes that died.
/// <para>
/// When the node could not work on the package at all, <see cref="FaultCode"/> says why and there is no
/// blob: the package's items have no answer from this node, and the work goes elsewhere. An item that
/// fails on its own is never that: it is a row with its execution.
/// </para>
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofResultBatchData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofResultBatchData other)
            return false;

        return ResultsBlobId.Is(other.ResultsBlobId)
               && Sha256.Is(other.Sha256)
               && SizeBytes.Is(other.SizeBytes)
               && ResultCount.Is(other.ResultCount)
               && Ticket.Is(other.Ticket)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && Degree.Is(other.Degree)
               && Kills.Is(other.Kills)
               && Restarts.Is(other.Restarts)
               && PeakBytes.Is(other.PeakBytes)
               && ExportBlobIds.Is(other.ExportBlobIds);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofResultBatchData Clone()
    {
        return new ProofResultBatchData
        {
            ResultsBlobId = ResultsBlobId,
            Sha256 = Sha256,
            SizeBytes = SizeBytes,
            ResultCount = ResultCount,
            Ticket = Ticket,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            Degree = Degree,
            Kills = Kills,
            Restarts = Restarts,
            PeakBytes = PeakBytes,
            ExportBlobIds = ExportBlobIds == null ? null : [.. ExportBlobIds]
        };
    }

    #endregion

    #region Properties

    /// <summary>The blob with the rows, which name the exports' blobs; empty when the node could not work on the package.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public Guid ResultsBlobId { get; set; }

    /// <summary>SHA-256 of the blob's bytes, lower-case hex; the host checks it before it reads a row.</summary>
    [MemoryPackOrder(1)]
    public string Sha256 { get; set; } = "";

    /// <summary>Size of the blob in bytes.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public long SizeBytes { get; set; }

    /// <summary>Rows in the blob: one for every item of the package.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int ResultCount { get; set; }

    /// <summary>The ticket of the package these rows answer. Never written to a document.</summary>
    [MemoryPackOrder(4)]
    public string Ticket { get; set; } = "";

    /// <summary>Empty when the node worked on the package; else why it could not, one of the node faults.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string FaultCode { get; set; } = "";

    /// <summary>The sentence that goes with the fault, in fixed words: never a path or a name of the machine.</summary>
    [MemoryPackOrder(6)]
    public string FaultMessage { get; set; } = "";

    /// <summary>The Lean processes the node ran at once for the package.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int Degree { get; set; }

    /// <summary>The processes a cap ended.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int Kills { get; set; }

    /// <summary>The pooled processes that died and were started again; their items ran again in fresh processes.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public int Restarts { get; set; }

    /// <summary>
    /// The largest peak of any Lean process tree of the batch, as the node's platform measures it; null
    /// when none was measured.
    /// </summary>
    [ToString]
    [MemoryPackOrder(10)]
    [ProofOptional<long>]
    public long? PeakBytes { get; set; }

    /// <summary>
    /// The blobs of the exports the rows name, each once, one a row at the most; null when they name
    /// none. The host refuses rows that name another one, or not all of these.
    /// </summary>
    [MemoryPackOrder(11)]
    public List<Guid>? ExportBlobIds { get; set; }

    #endregion
}
