using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the confirming machines said of one export against one challenge. Two equal answers of two machines settle
/// it; they are never both the machine that checked the item, so one of them at least is another. What two do not
/// settle goes to three more, and two equal ones of those with no tie settle it. One machine's word never does: it
/// can be the checker's own.
/// <para>
/// A machine that could not take the input gave no answer. When that had to do with the two blobs alone, the next
/// three are given other blobs of the same two exports, where there are others, so that one machine's broken blob
/// spoils no one else's confirmation. A machine whose pre-check refused the item's export did answer: no honest
/// checker returns such an export, so it refused it (<see cref="ProofIntakeKindConfirm.AnswerOf"/>).
/// </para>
/// </summary>
internal sealed class ProofConfirmRuling
{
    #region Constructors

    private ProofConfirmRuling(ProofLedgerRecordData first, IReadOnlyList<ProofLedgerRecordData> again)
    {
        Records = first.Copies.Exists(copy => ProofIntakeKindConfirm.RECORDS.Contains(copy.Confirm!.Refusal, StringComparer.Ordinal));

        var answers = Answered(first);
        var rounds = again.Select(Answered).ToList();
        Answers = [.. answers, .. rounds.SelectMany(round => round)];
        Rounds = [answers, .. rounds];

        var equal = answers.Count >= ProofFanOut.CONFIRMATIONS.Copies && answers.TrueForAll(answer => answer.Answer == answers[0].Answer);
        if (equal && !first.Surplus)
        {
            // Two that the platform did not say the packages of may be one machine's, and three more would be no better.
            var machines = answers.Count(answer => answer.Copy.Bound);
            Result = Of(machines >= ProofRowSettlement.MACHINES ? answers[0].Answer : null, ProofRunWords.COPIES, first, again, machines);
            return;
        }

        IsOpen = true;
        var settled = rounds.Select(Majority).Where(answer => answer.Answer != null).ToList();
        if (settled.Count > 0 && settled.TrueForAll(answer => answer.Answer == settled[0].Answer))
        {
            Result = Of(settled[0].Answer, ProofRunWords.DISPUTE, first, again, settled.Max(answer => answer.Machines));
            return;
        }

        var contradicted = Answers.Exists(answer => answer.Answer != Answers[0].Answer);
        Result = Of(null, "", first, again, contradicted ? 0 : Math.Min(1, Answers.Count(answer => answer.Copy.Bound)));
        if (contradicted)
            Result.Result = ProofRunWords.DISPUTED;
    }

    #endregion

    #region Functions

    /// <summary>What the machines said of a confirmation.</summary>
    /// <param name="first">Its record of the first round.</param>
    /// <param name="again">Its records of the last one: one for each pair of blobs that was sent; none when it was not sent again, or that round is not in yet.</param>
    /// <returns>The ruling.</returns>
    public static ProofConfirmRuling Of(ProofLedgerRecordData first, IReadOnlyList<ProofLedgerRecordData> again)
    {
        return new ProofConfirmRuling(first, again);
    }

    #endregion

    #region Tools

    private static List<((string Result, string Code) Answer, ProofLedgerCopyData Copy)> Answered(ProofLedgerRecordData record)
    {
        return [.. record.Copies.Select(copy => (Answer: ProofIntakeKindConfirm.AnswerOf(copy.Confirm!), Copy: copy)).Where(answer => answer.Answer != null).Select(answer => (Answer: answer.Answer!.Value, answer.Copy))];
    }

    private static ((string Result, string Code)? Answer, int Machines) Majority(List<((string Result, string Code) Answer, ProofLedgerCopyData Copy)> answers)
    {
        var groups = answers.GroupBy(answer => answer.Answer).OrderByDescending(group => group.Count()).ToList();
        var machines = groups.Count == 0 ? 0 : groups[0].Count(answer => answer.Copy.Bound);
        return machines >= ProofRowSettlement.MACHINES && (groups.Count == 1 || groups[1].Count() < groups[0].Count()) ? (groups[0].Key, machines) : (null, machines);
    }

    private static ProofRowConfirmationData Of((string Result, string Code)? answer, string settledBy, ProofLedgerRecordData first, IReadOnlyList<ProofLedgerRecordData> again, int machines)
    {
        return new ProofRowConfirmationData
        {
            Result = answer?.Result ?? ProofRunWords.UNAVAILABLE,
            Code = answer?.Code ?? "",
            SettledBy = answer == null ? "" : settledBy,
            Copies = ProofFanOut.CONFIRMATIONS.Copies + again.Count * ProofFanOut.RECONFIRMATIONS.Copies,
            Machines = machines
        };
    }

    #endregion

    #region Properties

    /// <summary>What the rows that share the confirmation say of it.</summary>
    public ProofRowConfirmationData Result { get; }

    /// <summary>Whether the first round did not settle it: it goes to three more machines.</summary>
    public bool IsOpen { get; }

    /// <summary>Whether a machine of the first round could not take the input for a reason that has to do with the two blobs alone.</summary>
    public bool Records { get; }

    /// <summary>The answers of both rounds.</summary>
    public List<((string Result, string Code) Answer, ProofLedgerCopyData Copy)> Answers { get; }

    /// <summary>The answers that are others than the settled one.</summary>
    public int Lies => Result.SettledBy.Length == 0 ? 0 : Answers.Count(answer => answer.Answer.Result != Result.Result || answer.Answer.Code != Result.Code);

    /// <summary>
    /// Whether it settled as a refusal that two machines of one round gave at the pre-check, each bound to its package:
    /// the export is none an honest checker returns (<see cref="ProofIntakeKindConfirm.CONTRADICTIONS"/>), so the items
    /// that returned it are checked anew (<see cref="ProofFanOut.REVIEWS"/>). A refusal of the comparator's is not: it
    /// can be the item's own matter, and leaves the acceptance as it is.
    /// </summary>
    public bool IsRefusedAtPrecheck => Result.Result == ProofRunWords.REFUSED && Result.SettledBy.Length > 0
                                       && Rounds.Exists(round => round.Count(answer => answer.Copy.Bound && ProofIntakeKindConfirm.IsContradiction(answer.Copy.Confirm!)) >= ProofRowSettlement.MACHINES);

    /// <summary>The answers of each round: the first, then one for each pair of blobs sent again.</summary>
    private List<List<((string Result, string Code) Answer, ProofLedgerCopyData Copy)>> Rounds { get; }

    #endregion
}
