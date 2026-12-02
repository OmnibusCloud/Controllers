using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The compiled form's fast stage: its state, and when it ran its outcome, execution, modules, copies,
/// agreement, the slowest copy's time and what it trusts.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateFastData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateFastData other)
            return false;

        return State.Is(other.State)
               && Outcome.Is(other.Outcome)
               && Execution.Is(other.Execution)
               && Modules.Is(other.Modules)
               && Copies.Is(other.Copies)
               && MachinesAgreed.Is(other.MachinesAgreed)
               && SettledBy.Is(other.SettledBy)
               && Seconds.Is(other.Seconds, tolerance)
               && Trusted.Is(other.Trusted);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateFastData Clone()
    {
        return new ProofCertificateFastData
        {
            State = State,
            Outcome = Outcome,
            Execution = Execution,
            Modules = Modules,
            Copies = Copies,
            MachinesAgreed = MachinesAgreed,
            SettledBy = SettledBy,
            Seconds = Seconds,
            Trusted = Trusted
        };
    }

    #endregion

    #region Properties

    /// <summary><c>state</c>: <c>run</c> or <c>not_run</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string State { get; set; } = "";

    /// <summary><c>outcome</c>; null when not run.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string? Outcome { get; set; }

    /// <summary><c>execution</c>; null when not run.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string? Execution { get; set; }

    /// <summary><c>modules</c> replayed; null when not run.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int? Modules { get; set; }

    /// <summary><c>copies</c>; null when not run.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int? Copies { get; set; }

    /// <summary><c>machines_agreed</c>; null when not run.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public int? MachinesAgreed { get; set; }

    /// <summary><c>settled_by</c>; null when not run.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string? SettledBy { get; set; }

    /// <summary><c>seconds</c>: the slowest completed copy; null when no copy completed.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public double? Seconds { get; set; }

    /// <summary><c>trusted</c>: a fixed sentence; null when not run.</summary>
    [MemoryPackOrder(8)]
    public string? Trusted { get; set; }

    #endregion
}
