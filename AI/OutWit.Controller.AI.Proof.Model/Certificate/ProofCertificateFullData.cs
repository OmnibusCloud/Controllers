using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The full stage: its state, and when it ran its outcome, its verifications (<c>compare</c> first,
/// then <c>kernel</c>), the declarations of the closure replayed and what it trusts.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateFullData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateFullData other)
            return false;

        return State.Is(other.State)
               && Outcome.Is(other.Outcome)
               && Verifications.Is(other.Verifications)
               && Declarations.Is(other.Declarations)
               && Trusted.Is(other.Trusted);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateFullData Clone()
    {
        return new ProofCertificateFullData
        {
            State = State,
            Outcome = Outcome,
            Verifications = [.. Verifications.Select(item => item.Clone())],
            Declarations = Declarations,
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

    /// <summary><c>verifications</c>; empty when not run.</summary>
    [MemoryPackOrder(2)]
    public List<ProofCertificateVerificationData> Verifications { get; set; } = [];

    /// <summary><c>declarations</c>: the constants of the pre-check; null when the pre-check did not settle.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public long? Declarations { get; set; }

    /// <summary><c>trusted</c>: a fixed sentence; null when not run.</summary>
    [MemoryPackOrder(4)]
    public string? Trusted { get; set; }

    #endregion
}
