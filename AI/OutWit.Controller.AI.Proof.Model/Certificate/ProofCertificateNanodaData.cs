using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The second kernel's configuration as the run gave it: the threads, the kernel extensions, and the
/// axiom policy.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateNanodaData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateNanodaData other)
            return false;

        return Threads.Is(other.Threads)
               && Extensions.Is(other.Extensions)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateNanodaData Clone()
    {
        return new ProofCertificateNanodaData
        {
            Threads = Threads,
            Extensions = [.. Extensions],
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative
        };
    }

    #endregion

    #region Properties

    /// <summary>The threads.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Threads { get; set; }

    /// <summary>The kernel extensions (Nat, String).</summary>
    [MemoryPackOrder(1)]
    public List<string> Extensions { get; set; } = [];

    /// <summary><c>permitted_axioms</c>.</summary>
    [MemoryPackOrder(2)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary><c>allow_native</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public bool AllowNative { get; set; }

    #endregion
}
