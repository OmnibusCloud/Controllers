using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One verification of the full stage as settled from its copies: the program and kernel, the outcome
/// and execution, the settled copies' ending, how many copies were asked and completed and how many
/// bound machines agreed, how it was settled, the slowest copy's time, the largest peak, the caps and
/// the copies by sandbox.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateVerificationData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateVerificationData other)
            return false;

        return Verification.Is(other.Verification)
               && Program.Is(other.Program)
               && Kernel.Is(other.Kernel)
               && Version.Is(other.Version)
               && Outcome.Is(other.Outcome)
               && Execution.Is(other.Execution)
               && Ending.Check(other.Ending)
               && CopiesAsked.Is(other.CopiesAsked)
               && CopiesCompleted.Is(other.CopiesCompleted)
               && MachinesAgreed.Is(other.MachinesAgreed)
               && SettledBy.Is(other.SettledBy)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes)
               && Caps.Check(other.Caps)
               && Sandboxes.Is(other.Sandboxes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateVerificationData Clone()
    {
        return new ProofCertificateVerificationData
        {
            Verification = Verification,
            Program = Program,
            Kernel = Kernel,
            Version = Version,
            Outcome = Outcome,
            Execution = Execution,
            Ending = Ending?.Clone(),
            CopiesAsked = CopiesAsked,
            CopiesCompleted = CopiesCompleted,
            MachinesAgreed = MachinesAgreed,
            SettledBy = SettledBy,
            Seconds = Seconds,
            PeakBytes = PeakBytes,
            Caps = Caps?.Clone(),
            Sandboxes = [.. Sandboxes.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>verification</c>: <c>compare</c> or <c>kernel</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verification { get; set; } = "";

    /// <summary><c>program</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Program { get; set; } = "";

    /// <summary><c>kernel</c>: the kernel it runs.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Kernel { get; set; } = "";

    /// <summary><c>version</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Version { get; set; } = "";

    /// <summary><c>outcome</c>.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Outcome { get; set; } = "";

    /// <summary><c>execution</c>.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Execution { get; set; } = "";

    /// <summary><c>ending</c>; null when no copy ended by itself.</summary>
    [MemoryPackOrder(6)]
    public ProofEndingData? Ending { get; set; }

    /// <summary><c>copies_asked</c>.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int CopiesAsked { get; set; }

    /// <summary><c>copies_completed</c>.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int CopiesCompleted { get; set; }

    /// <summary><c>machines_agreed</c>: bound copies of one fan-out that gave the settled answer.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public int MachinesAgreed { get; set; }

    /// <summary><c>settled_by</c>; empty when nothing settled.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string SettledBy { get; set; } = "";

    /// <summary><c>seconds</c>: the slowest completed copy; null when no copy completed.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public double? Seconds { get; set; }

    /// <summary>
    /// <c>peak_bytes</c>: the largest peak of any copy as its platform measures it; null when none was
    /// measured.
    /// </summary>
    [ToString]
    [MemoryPackOrder(12)]
    public long? PeakBytes { get; set; }

    /// <summary><c>caps</c>; null when they were never resolved.</summary>
    [MemoryPackOrder(13)]
    public ProofCapsData? Caps { get; set; }

    /// <summary><c>sandboxes</c>: the copies by sandbox word.</summary>
    [MemoryPackOrder(14)]
    public List<ProofCountData> Sandboxes { get; set; } = [];

    #endregion
}
