using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// What a certificate's settled state comes to: its three outcomes with the reasons of a partial
/// assurance, its refusal, the alarms it raises, the state and outcome of each stage, and the words of
/// its dimensions. Made by one pure function (<see cref="ProofCertificateSettlement"/>), which the
/// certificate, the report and the integrity document all read.
/// </summary>
public sealed class ProofCertificateSettlementData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateSettlementData other)
            return false;

        return Outcome.Is(other.Outcome)
               && Execution.Is(other.Execution)
               && Assurance.Is(other.Assurance)
               && AssuranceReasons.Is(other.AssuranceReasons)
               && RefusalCode.Is(other.RefusalCode)
               && RefusalWhere.Is(other.RefusalWhere)
               && Alarms.Is(other.Alarms)
               && FullState.Is(other.FullState)
               && FullOutcome.Is(other.FullOutcome)
               && FastState.Is(other.FastState)
               && FastOutcome.Is(other.FastOutcome)
               && StatementIntegrity.Is(other.StatementIntegrity)
               && AxiomIntegrity.Is(other.AxiomIntegrity)
               && KernelVerification.Is(other.KernelVerification)
               && KernelScope.Is(other.KernelScope)
               && ExecutionIntegrity.Is(other.ExecutionIntegrity)
               && Binding.Is(other.Binding)
               && Disputes.Is(other.Disputes)
               && CheckedBy.Is(other.CheckedBy);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateSettlementData Clone()
    {
        return new ProofCertificateSettlementData
        {
            Outcome = Outcome,
            Execution = Execution,
            Assurance = Assurance,
            AssuranceReasons = [.. AssuranceReasons],
            RefusalCode = RefusalCode,
            RefusalWhere = RefusalWhere,
            Alarms = [.. Alarms],
            FullState = FullState,
            FullOutcome = FullOutcome,
            FastState = FastState,
            FastOutcome = FastOutcome,
            StatementIntegrity = StatementIntegrity,
            AxiomIntegrity = AxiomIntegrity,
            KernelVerification = KernelVerification,
            KernelScope = KernelScope,
            ExecutionIntegrity = ExecutionIntegrity,
            Binding = Binding,
            Disputes = Disputes,
            CheckedBy = CheckedBy
        };
    }

    #endregion

    #region Properties

    /// <summary>The mathematical outcome.</summary>
    [ToString]
    public string Outcome { get; set; } = "";

    /// <summary>
    /// The execution of the earliest required step that did not complete; <c>completed</c> when every one
    /// did.
    /// </summary>
    [ToString]
    public string Execution { get; set; } = "";

    /// <summary>The assurance.</summary>
    [ToString]
    public string Assurance { get; set; } = "";

    /// <summary>Why it is partial, in the order of the reasons' list; empty otherwise.</summary>
    public List<string> AssuranceReasons { get; set; } = [];

    /// <summary>The refusal's code; empty without one.</summary>
    [ToString]
    public string RefusalCode { get; set; } = "";

    /// <summary>Where it was found; empty without one.</summary>
    [ToString]
    public string RefusalWhere { get; set; } = "";

    /// <summary>The alarms the certificate raises, in the order of the alarms' list.</summary>
    public List<string> Alarms { get; set; } = [];

    /// <summary><c>run</c> or <c>not_run</c>.</summary>
    [ToString]
    public string FullState { get; set; } = "";

    /// <summary>The full stage's outcome; null when it did not run.</summary>
    [ToString]
    public string? FullOutcome { get; set; }

    /// <summary><c>run</c> or <c>not_run</c>.</summary>
    [ToString]
    public string FastState { get; set; } = "";

    /// <summary>The fast stage's outcome; null when it did not run.</summary>
    [ToString]
    public string? FastOutcome { get; set; }

    /// <summary>Statement integrity.</summary>
    [ToString]
    public string StatementIntegrity { get; set; } = "";

    /// <summary>Axiom integrity.</summary>
    [ToString]
    public string AxiomIntegrity { get; set; } = "";

    /// <summary>Kernel verification.</summary>
    [ToString]
    public string KernelVerification { get; set; } = "";

    /// <summary>Kernel verification's scope.</summary>
    [ToString]
    public string KernelScope { get; set; } = "";

    /// <summary>Execution integrity.</summary>
    [ToString]
    public string ExecutionIntegrity { get; set; } = "";

    /// <summary>The binding.</summary>
    [ToString]
    public string Binding { get; set; } = "";

    /// <summary>The steps that went to a dispute round.</summary>
    [ToString]
    public int Disputes { get; set; }

    /// <summary>
    /// <c>statement_integrity.checked_by</c>: <c>compare</c>, or <c>statement_check</c> when the compiled
    /// form's check without a kernel decided the statement; null when it is <c>not_checked</c>.
    /// </summary>
    public string? CheckedBy { get; set; }

    #endregion
}
