using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// What a <c>check</c> row's settled state comes to: the words of the row as the results write them,
/// whether its heartbeats are kept, whether its answers fell on either side of the budget, and the
/// alarms it raises. Made by one pure function (<see cref="ProofRowSettlement"/>).
/// </summary>
public sealed class ProofRowSettlementData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofRowSettlementData other)
            return false;

        return Status.Is(other.Status)
               && Code.Is(other.Code)
               && Verdict.Is(other.Verdict)
               && Execution.Is(other.Execution)
               && Path.Is(other.Path)
               && ConfirmationResult.Is(other.ConfirmationResult)
               && ConfirmationScope.Is(other.ConfirmationScope)
               && ConfirmationCode.Is(other.ConfirmationCode)
               && ConfirmationCopies.Is(other.ConfirmationCopies)
               && ConfirmationMachines.Is(other.ConfirmationMachines)
               && ConfirmationSettledBy.Is(other.ConfirmationSettledBy)
               && Counted.Is(other.Counted)
               && RecheckResult.Is(other.RecheckResult)
               && RecheckVerdict.Is(other.RecheckVerdict)
               && Copies.Is(other.Copies)
               && SettledBy.Is(other.SettledBy)
               && Assurance.Is(other.Assurance)
               && ExpectedAgreement.Is(other.ExpectedAgreement)
               && HeartbeatsKept.Is(other.HeartbeatsKept)
               && Flip.Is(other.Flip)
               && Alarms.Is(other.Alarms)
               && Answer.Is(other.Answer);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofRowSettlementData Clone()
    {
        return new ProofRowSettlementData
        {
            Status = Status,
            Code = Code,
            Verdict = Verdict,
            Execution = Execution,
            Path = Path,
            ConfirmationResult = ConfirmationResult,
            ConfirmationScope = ConfirmationScope,
            ConfirmationCode = ConfirmationCode,
            ConfirmationCopies = ConfirmationCopies,
            ConfirmationMachines = ConfirmationMachines,
            ConfirmationSettledBy = ConfirmationSettledBy,
            Counted = Counted,
            RecheckResult = RecheckResult,
            RecheckVerdict = RecheckVerdict,
            Copies = Copies,
            SettledBy = SettledBy,
            Assurance = Assurance,
            ExpectedAgreement = ExpectedAgreement,
            HeartbeatsKept = HeartbeatsKept,
            Flip = Flip,
            Alarms = [.. Alarms],
            Answer = Answer
        };
    }

    #endregion

    #region Properties

    /// <summary><c>status</c>.</summary>
    [ToString]
    public string Status { get; set; } = "";

    /// <summary><c>code</c>.</summary>
    [ToString]
    public string Code { get; set; } = "";

    /// <summary><c>verdict</c>.</summary>
    [ToString]
    public string Verdict { get; set; } = "";

    /// <summary><c>execution</c>.</summary>
    [ToString]
    public string Execution { get; set; } = "";

    /// <summary><c>path</c>.</summary>
    [ToString]
    public string Path { get; set; } = "";

    /// <summary><c>confirmation.result</c>.</summary>
    [ToString]
    public string ConfirmationResult { get; set; } = "";

    /// <summary><c>confirmation.scope</c>.</summary>
    [ToString]
    public string ConfirmationScope { get; set; } = "";

    /// <summary><c>confirmation.code</c>.</summary>
    [ToString]
    public string ConfirmationCode { get; set; } = "";

    /// <summary><c>confirmation.copies</c>.</summary>
    [ToString]
    public int ConfirmationCopies { get; set; }

    /// <summary><c>confirmation.machines</c>.</summary>
    [ToString]
    public int ConfirmationMachines { get; set; }

    /// <summary><c>confirmation.settled_by</c>.</summary>
    [ToString]
    public string ConfirmationSettledBy { get; set; } = "";

    /// <summary><c>counted</c>.</summary>
    [ToString]
    public string Counted { get; set; } = "";

    /// <summary><c>recheck.result</c>; null when the row was not re-checked.</summary>
    [ToString]
    public string? RecheckResult { get; set; }

    /// <summary><c>recheck.verdict</c>; null when the row was not re-checked.</summary>
    [ToString]
    public string? RecheckVerdict { get; set; }

    /// <summary><c>copies</c>: the answers the verdict rests on.</summary>
    [ToString]
    public int Copies { get; set; }

    /// <summary><c>settled_by</c>.</summary>
    [ToString]
    public string SettledBy { get; set; } = "";

    /// <summary><c>assurance</c>.</summary>
    [ToString]
    public string Assurance { get; set; } = "";

    /// <summary><c>expected_agreement</c>.</summary>
    [ToString]
    public string ExpectedAgreement { get; set; } = "";

    /// <summary>Whether the row keeps its heartbeats: only when its settled copy completed.</summary>
    [ToString]
    public bool HeartbeatsKept { get; set; }

    /// <summary>
    /// Whether the row's answers fell on either side of the budget: reported apart, never counted as a
    /// disagreement.
    /// </summary>
    [ToString]
    public bool Flip { get; set; }

    /// <summary>The alarms the row raises.</summary>
    public List<string> Alarms { get; set; } = [];

    /// <summary>
    /// The answer of the state the row is written from: <see cref="ProofRowSettlement.FIRST"/>,
    /// <see cref="ProofRowSettlement.RECHECK"/> or <see cref="ProofRowSettlement.DISPUTE"/>; empty for a row
    /// without a settled answer. It is no member of the row.
    /// </summary>
    [ToString]
    public string Answer { get; set; } = "";

    #endregion
}
