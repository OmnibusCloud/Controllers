using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Certificate;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The certificate of a <c>replay</c> (<c>proof-certificate/1</c>): one document a lab can publish. It
/// always carries the three outcomes (mathematical, execution, assurance) with the reasons of a partial
/// assurance, the refusal of an input refused before any kernel, the claim, the five dimensions, the
/// inputs, the versions, the stages, how a reader checks it alone, and the sentences a reader must
/// know. A run that ends early still writes a valid certificate: a member a step computes is null when
/// that step never ran or none of its copies completed.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateData other)
            return false;

        return Outcome.Is(other.Outcome)
               && Execution.Is(other.Execution)
               && Assurance.Is(other.Assurance)
               && AssuranceReasons.Is(other.AssuranceReasons)
               && Refusal.Check(other.Refusal)
               && Claim.Check(other.Claim)
               && Dimensions.Check(other.Dimensions)
               && Inputs.Check(other.Inputs)
               && Versions.Check(other.Versions)
               && Stages.Check(other.Stages)
               && Recheck.Check(other.Recheck)
               && Messages.Is(other.Messages);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateData Clone()
    {
        return new ProofCertificateData
        {
            Outcome = Outcome,
            Execution = Execution,
            Assurance = Assurance,
            AssuranceReasons = [.. AssuranceReasons],
            Refusal = Refusal?.Clone(),
            Claim = Claim.Clone(),
            Dimensions = Dimensions.Clone(),
            Inputs = Inputs.Clone(),
            Versions = Versions.Clone(),
            Stages = Stages.Clone(),
            Recheck = Recheck.Clone(),
            Messages = [.. Messages]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>outcome</c>: the mathematical outcome.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Outcome { get; set; } = "";

    /// <summary>
    /// <c>execution</c>: <c>completed</c> when every required step completed; otherwise that of the
    /// earliest required step that did not, in the pipeline's order.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Execution { get; set; } = "";

    /// <summary><c>assurance</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Assurance { get; set; } = "";

    /// <summary><c>assurance_reasons</c>: empty when complete.</summary>
    [MemoryPackOrder(3)]
    public List<string> AssuranceReasons { get; set; } = [];

    /// <summary><c>refusal</c>: the input refused before any kernel; null otherwise.</summary>
    [MemoryPackOrder(4)]
    public ProofCertificateRefusalData? Refusal { get; set; }

    /// <summary><c>claim</c>.</summary>
    [MemoryPackOrder(5)]
    public ProofCertificateClaimData Claim { get; set; } = new();

    /// <summary><c>dimensions</c>.</summary>
    [MemoryPackOrder(6)]
    public ProofCertificateDimensionsData Dimensions { get; set; } = new();

    /// <summary><c>inputs</c>.</summary>
    [MemoryPackOrder(7)]
    public ProofCertificateInputsData Inputs { get; set; } = new();

    /// <summary><c>versions</c>.</summary>
    [MemoryPackOrder(8)]
    public ProofCertificateVersionsData Versions { get; set; } = new();

    /// <summary><c>stages</c>.</summary>
    [MemoryPackOrder(9)]
    public ProofCertificateStagesData Stages { get; set; } = new();

    /// <summary><c>recheck</c>: how a reader checks it alone.</summary>
    [MemoryPackOrder(10)]
    public ProofCertificateRecheckData Recheck { get; set; } = new();

    /// <summary><c>messages</c>: fixed sentences, each when it applies.</summary>
    [MemoryPackOrder(11)]
    public List<string> Messages { get; set; } = [];

    #endregion
}
