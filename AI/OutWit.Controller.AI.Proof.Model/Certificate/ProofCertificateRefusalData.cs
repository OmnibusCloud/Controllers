using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The input a certificate refuses before any kernel: the code, where it was found, and a fixed
/// sentence.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateRefusalData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateRefusalData other)
            return false;

        return Code.Is(other.Code)
               && Where.Is(other.Where)
               && Message.Is(other.Message);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateRefusalData Clone()
    {
        return new ProofCertificateRefusalData
        {
            Code = Code,
            Where = Where,
            Message = Message
        };
    }

    #endregion

    #region Properties

    /// <summary><c>code</c>: a pre-check code, or one of the refusals a certificate states.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Code { get; set; } = "";

    /// <summary><c>where</c>: <c>precheck</c>, <c>caps</c>, <c>profile</c>, <c>challenge</c> or <c>files</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Where { get; set; } = "";

    /// <summary><c>message</c>: a fixed sentence.</summary>
    [MemoryPackOrder(2)]
    public string Message { get; set; } = "";

    #endregion
}
