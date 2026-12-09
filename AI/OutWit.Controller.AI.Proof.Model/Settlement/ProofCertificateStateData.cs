using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// Everything a <c>replay</c>'s certificate is settled from: the form and the stages the job asked for,
/// whether the profile is the pinned one, the binding of the run's results, and each step of the
/// pipeline as the host settled it, null when it never ran. The compiled form's statement check,
/// which the copies of its export run on the export they made, is settled from those copies as a
/// step of its own: its refusal ends the job, and its pass is the fast stage's word on the statement.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateStateData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateStateData other)
            return false;

        return Form.Is(other.Form)
               && Stages.Is(other.Stages)
               && ProfilePinned.Is(other.ProfilePinned)
               && Binding.Is(other.Binding)
               && Profile.Check(other.Profile)
               && ChallengeExport.Check(other.ChallengeExport)
               && ExportCompiled.Check(other.ExportCompiled)
               && Fast.Check(other.Fast)
               && Caps.Check(other.Caps)
               && Precheck.Check(other.Precheck)
               && Compare.Check(other.Compare)
               && Kernel.Check(other.Kernel)
               && StatementCheck.Check(other.StatementCheck)
               && DefinesNotation.Is(other.DefinesNotation);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateStateData Clone()
    {
        return new ProofCertificateStateData
        {
            Form = Form,
            Stages = Stages,
            ProfilePinned = ProfilePinned,
            Binding = Binding,
            Profile = Profile?.Clone(),
            ChallengeExport = ChallengeExport?.Clone(),
            ExportCompiled = ExportCompiled?.Clone(),
            Fast = Fast?.Clone(),
            Caps = Caps?.Clone(),
            Precheck = Precheck?.Clone(),
            Compare = Compare?.Clone(),
            Kernel = Kernel?.Clone(),
            StatementCheck = StatementCheck?.Clone(),
            DefinesNotation = DefinesNotation
        };
    }

    #endregion

    #region Properties

    /// <summary><c>export</c> or <c>compiled</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Form { get; set; } = "";

    /// <summary><c>full</c>, <c>fast</c> or <c>both</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Stages { get; set; } = "";

    /// <summary>Whether the revision is the <c>check</c> profile's, which the controller pins: no profile is made.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public bool ProfilePinned { get; set; }

    /// <summary>The binding of the run's results: <c>bound</c>, <c>unbound</c>, <c>mixed</c>, <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Binding { get; set; } = "";

    /// <summary>The profile made on two machines; null when it was not made.</summary>
    [MemoryPackOrder(4)]
    public ProofStepData? Profile { get; set; }

    /// <summary>The challenge's export; null when it never ran.</summary>
    [MemoryPackOrder(5)]
    public ProofStepData? ChallengeExport { get; set; }

    /// <summary>The compiled form's export; null when it never ran.</summary>
    [MemoryPackOrder(6)]
    public ProofStepData? ExportCompiled { get; set; }

    /// <summary>The fast stage; null when it never ran.</summary>
    [MemoryPackOrder(7)]
    public ProofStepData? Fast { get; set; }

    /// <summary>The caps the host computed before dispatch; null when it never computed them.</summary>
    [MemoryPackOrder(8)]
    public ProofStepData? Caps { get; set; }

    /// <summary>
    /// The pre-check, as the copies of <c>compare</c> and <c>kernel</c> settled it; null when it did not
    /// settle.
    /// </summary>
    [MemoryPackOrder(9)]
    public ProofStepData? Precheck { get; set; }

    /// <summary><c>compare</c>; null when it never ran.</summary>
    [MemoryPackOrder(10)]
    public ProofStepData? Compare { get; set; }

    /// <summary><c>kernel</c>; null when it never ran.</summary>
    [MemoryPackOrder(11)]
    public ProofStepData? Kernel { get; set; }

    /// <summary>
    /// The compiled form's statement check without a kernel (the comparator's own check, run by each
    /// copy of the export on the export it made): <c>accepted</c> when it passed, or the refusal it
    /// settled (<c>statement_mismatch</c>, <c>axioms_refused</c>); its axioms those the export uses.
    /// Null in the export form and when no copy's export reached it.
    /// </summary>
    [MemoryPackOrder(12)]
    public ProofStepData? StatementCheck { get; set; }

    /// <summary>
    /// Whether a module of the challenge defines notation of its own: the certificate then tells its reader to read the
    /// statements with it. The host reads it from the challenge's modules, by the rules they passed.
    /// </summary>
    [ToString]
    [MemoryPackOrder(13)]
    public bool DefinesNotation { get; set; }

    #endregion
}
