using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>Kernel verification: the word, its scope, and per kernel its outcome and how many machines agreed.</summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateKernelsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateKernelsData other)
            return false;

        return Result.Is(other.Result)
               && Scope.Is(other.Scope)
               && Kernels.Is(other.Kernels);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateKernelsData Clone()
    {
        return new ProofCertificateKernelsData
        {
            Result = Result,
            Scope = Scope,
            Kernels = [.. Kernels.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>result</c>: <c>two_kernels</c>, <c>one_kernel</c>, <c>rejected</c>, <c>not_checked</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Result { get; set; } = "";

    /// <summary><c>scope</c>: <c>closure</c> or <c>project</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Scope { get; set; } = "";

    /// <summary><c>kernels</c>.</summary>
    [MemoryPackOrder(2)]
    public List<ProofCertificateKernelData> Kernels { get; set; } = [];

    #endregion
}
