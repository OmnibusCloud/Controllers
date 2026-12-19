using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Wire;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// One item's row as a <c>check</c> node returns it, inside the blob of a result package: which item,
/// under which ticket, what Lean's elaboration came to, how its process ended and on which path, the
/// first error, the axioms, the heartbeats, and the digest of an accepted declaration's export. Nothing
/// here names a machine or a platform.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofResultData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofResultData other)
            return false;

        return Index.Is(other.Index)
               && Id.Is(other.Id)
               && Ticket.Is(other.Ticket)
               && Status.Is(other.Status)
               && Code.Is(other.Code)
               && Verdict.Is(other.Verdict)
               && Execution.Is(other.Execution)
               && Path.Is(other.Path)
               && Error.Check(other.Error)
               && ErrorKind.Is(other.ErrorKind)
               && Errors.Is(other.Errors)
               && Axioms.Is(other.Axioms)
               && Heartbeats.Is(other.Heartbeats)
               && ExportSha256.Is(other.ExportSha256)
               && ExportBytes.Is(other.ExportBytes)
               && Seconds.Is(other.Seconds, tolerance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofResultData Clone()
    {
        return new ProofResultData
        {
            Index = Index,
            Id = Id,
            Ticket = Ticket,
            Status = Status,
            Code = Code,
            Verdict = Verdict,
            Execution = Execution,
            Path = Path,
            Error = Error?.Clone(),
            ErrorKind = ErrorKind,
            Errors = Errors,
            Axioms = [.. Axioms],
            Heartbeats = Heartbeats,
            ExportSha256 = ExportSha256,
            ExportBytes = ExportBytes,
            Seconds = Seconds
        };
    }

    #endregion

    #region Properties

    /// <summary>The item's index in its set.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The item's id.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Id { get; set; } = "";

    /// <summary>The ticket of the package the row answers. Never written to a document.</summary>
    [MemoryPackOrder(2)]
    public string Ticket { get; set; } = "";

    /// <summary>
    /// <c>ok</c> when the item ran; <c>refused</c> when the node's own sanitizer refused it (the host
    /// checks with the same code first).
    /// </summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Status { get; set; } = "";

    /// <summary>The refusal's code; empty for <c>ok</c>.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Code { get; set; } = "";

    /// <summary>
    /// What Lean's elaboration came to (<c>accepted</c>, <c>rejected</c>, ...); <c>none</c> for a refused
    /// row.
    /// </summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Verdict { get; set; } = "";

    /// <summary>How the process ended; <c>none</c> for a refused row.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string Execution { get; set; } = "";

    /// <summary>
    /// The process path that gave the answer: <c>pool</c>, <c>fresh</c>; <c>none</c> when no Lean process
    /// ran.
    /// </summary>
    [ToString]
    [MemoryPackOrder(7)]
    public string Path { get; set; } = "";

    /// <summary>The first error; null when Lean reported none.</summary>
    [MemoryPackOrder(8)]
    public ProofErrorData? Error { get; set; }

    /// <summary>The first error's class; empty without one.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public string ErrorKind { get; set; } = "";

    /// <summary>Lean's error messages about the item.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public int Errors { get; set; }

    /// <summary>The axioms the declaration uses, sorted.</summary>
    [MemoryPackOrder(11)]
    public List<string> Axioms { get; set; } = [];

    /// <summary>The declaration's heartbeats; null when nobody measured them.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    [ProofOptional<long>]
    public long? Heartbeats { get; set; }

    /// <summary>An accepted declaration's export: its SHA-256; null otherwise.</summary>
    [MemoryPackOrder(13)]
    public string? ExportSha256 { get; set; }

    /// <summary>An accepted declaration's export: its size in bytes; null otherwise.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    [ProofOptional<long>]
    public long? ExportBytes { get; set; }

    /// <summary>The item's wall time in seconds; null when unmeasured.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    [ProofOptional<double>]
    public double? Seconds { get; set; }

    #endregion
}
