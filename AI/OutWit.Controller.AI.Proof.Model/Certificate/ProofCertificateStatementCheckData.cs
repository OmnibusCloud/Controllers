using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The compiled form's statement check: the comparator's own statement check and axiom audit (the part of
/// <c>lake comparator</c> before its kernels), run alone by each copy of <c>Proof.ExportCompiled</c> on the
/// export it made, right after the pre-check, against the challenge's export. No kernel runs, so its claim is
/// the statement and the axioms only. The members a step computes are null when no copy completed or the
/// copies did not settle.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateStatementCheckData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateStatementCheckData other)
            return false;

        return Outcome.Is(other.Outcome)
               && Message.Is(other.Message)
               && Function.Is(other.Function)
               && Version.Is(other.Version)
               && Kernel.Is(other.Kernel)
               && AxiomsUsed.Is(other.AxiomsUsed)
               && CopiesAsked.Is(other.CopiesAsked)
               && CopiesCompleted.Is(other.CopiesCompleted)
               && MachinesAgreed.Is(other.MachinesAgreed)
               && SettledBy.Is(other.SettledBy)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateStatementCheckData Clone()
    {
        return new ProofCertificateStatementCheckData
        {
            Outcome = Outcome,
            Message = Message,
            Function = Function,
            Version = Version,
            Kernel = Kernel,
            AxiomsUsed = AxiomsUsed is null ? null : [.. AxiomsUsed],
            CopiesAsked = CopiesAsked,
            CopiesCompleted = CopiesCompleted,
            MachinesAgreed = MachinesAgreed,
            SettledBy = SettledBy,
            Seconds = Seconds,
            PeakBytes = PeakBytes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>outcome</c>: <c>passed</c>, <c>statement_mismatch</c>, <c>axioms_refused</c>; null when no copy completed or the copies did not settle.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string? Outcome { get; set; }

    /// <summary><c>message</c>: the comparator's message of a refusal, normalised and cut; null for <c>passed</c> and when there is no outcome.</summary>
    [MemoryPackOrder(1)]
    public string? Message { get; set; }

    /// <summary><c>function</c>: the comparator's function that ran.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Function { get; set; } = "";

    /// <summary><c>version</c>: the pinned toolchain's version.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Version { get; set; } = "";

    /// <summary><c>kernel</c>: <c>not_run</c>, always.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Kernel { get; set; } = "";

    /// <summary><c>axioms_used</c>: every axiom a constant of the export refers to, as the comparator's own audit lists them, sorted; null when the check did not pass.</summary>
    [MemoryPackOrder(5)]
    public List<string>? AxiomsUsed { get; set; }

    /// <summary><c>copies_asked</c>.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int CopiesAsked { get; set; }

    /// <summary><c>copies_completed</c>.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int CopiesCompleted { get; set; }

    /// <summary><c>machines_agreed</c>: bound copies of one fan-out that gave the settled answer (a number, never which).</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int MachinesAgreed { get; set; }

    /// <summary><c>settled_by</c>: <c>one_copy</c>, <c>copies</c>, <c>dispute</c>; empty when it did not settle.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public string SettledBy { get; set; } = "";

    /// <summary><c>seconds</c>: the slowest completed copy; null when none completed.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public double? Seconds { get; set; }

    /// <summary><c>peak_bytes</c>: the largest peak of any copy, as its platform measures it; null when none was measured.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public long? PeakBytes { get; set; }

    #endregion
}
