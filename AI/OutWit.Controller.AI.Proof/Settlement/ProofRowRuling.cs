using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the run has of one item at any moment, and what follows from it: whether it goes out again and why, and what
/// its row settles to. One reading of the run's ledger, which the plans and the documents share, so nothing is sent
/// for a reason the documents do not know.
/// <list type="bullet">
/// <item>An item without an answer goes to two more machines (the repair round). Its answer is theirs; what comes
/// short of two equal ones is for three more.</item>
/// <item>A settled item of another verdict than <c>accepted</c> that rests on one machine's word can be looked at
/// again: the sample takes some of them, and two machines check each anew.</item>
/// <item>Three more machines are asked when the answers of two differ or are fewer than two, when a re-check of two
/// says accepted where the first answer did not, and when more answers came than were asked for. Equal answers the
/// platform did not say the packages of are not sent again: no machine can settle more in such a run.</item>
/// </list>
/// </summary>
internal sealed class ProofRowRuling
{
    #region Constructors

    private ProofRowRuling(int index, ProofRowRound items, ProofRowRound? repair, ProofRowRound? recheck, ProofRowRound? dispute)
    {
        Index = index;
        Items = items;
        Repair = repair;
        Recheck = recheck;
        Dispute = dispute;
        First = items.Answers.Count > 0 || repair == null ? items : repair;
        Cause = First.Answers.Count == 0 ? null : CauseOfFirst() ?? (recheck == null ? null : CauseOfRecheck(recheck));
        Answers = [.. new[] { items, repair, recheck, dispute }.OfType<ProofRowRound>().SelectMany(round => round.Answers)];
    }

    #endregion

    #region Functions

    /// <summary>
    /// What the run has of an item.
    /// </summary>
    /// <param name="items">Its record of the first fan-out.</param>
    /// <param name="repair">Its record of the repairs; null when it was not among them, or they are not in yet.</param>
    /// <param name="recheck">Its record of the re-checks; null in the same cases.</param>
    /// <param name="dispute">Its record of the third opinions; null in the same cases.</param>
    /// <returns>The ruling.</returns>
    public static ProofRowRuling Of(ProofLedgerRecordData items, ProofLedgerRecordData? repair = null, ProofLedgerRecordData? recheck = null, ProofLedgerRecordData? dispute = null)
    {
        return new ProofRowRuling(items.Index, ProofRowRound.Of(items)!, ProofRowRound.Of(repair), ProofRowRound.Of(recheck), ProofRowRound.Of(dispute));
    }

    /// <summary>
    /// The row's state, as its settlement reads it: the confirmation, the label and the binding of the confirming
    /// answers are the caller's to add.
    /// </summary>
    /// <returns>The state.</returns>
    public ProofRowStateData State()
    {
        if (First.Answers.Count == 0)
            return Unanswered();

        return new ProofRowStateData
        {
            Status = ProofRunWords.OK,
            First = First.Answer(),
            Recheck = Recheck?.Answer(),
            Dispute = Dispute?.Dispute(),
            Binding = Answers.TrueForAll(answer => answer.Copy.Bound) ? ProofRunWords.BOUND : ProofRunWords.UNBOUND,
            Flip = Answers.Exists(answer => answer.Key.IsFlip(Answers[0].Key))
        };
    }

    /// <summary>The node's row a settled row is written from.</summary>
    /// <param name="settled">What the state came to.</param>
    /// <returns>The row; null for a row without a settled answer.</returns>
    public ProofCheckRowData? RowOf(ProofRowSettlementData settled)
    {
        return KeyOf(settled) is { } key
            ? Round(settled).RowOf(key)
            : settled.Status == ProofRunWords.OK ? Ending()?.Check : null;
    }

    /// <summary>What a settled row says, as answers are compared.</summary>
    /// <param name="settled">What the state came to.</param>
    /// <returns>The key; null for a row no answer settled.</returns>
    public ProofAnswerKey? KeyOf(ProofRowSettlementData settled)
    {
        if (settled.Status != ProofRunWords.OK || First.Answers.Count == 0)
            return null;

        var round = Round(settled);
        return round == Dispute && settled.SettledBy == ProofRunWords.DISPUTE ? round.Groups[0].Key : round.Common;
    }

    /// <summary>
    /// The answers that are lies: those that cannot be right beside the settled one. One machine's word convicts
    /// nobody, and an answer on the other side of the budget is none.
    /// </summary>
    /// <param name="settled">What the state came to.</param>
    /// <returns>How many.</returns>
    public int Lies(ProofRowSettlementData settled)
    {
        return settled.SettledBy != ProofRunWords.ONE_COPY && KeyOf(settled) is { } key ? Answers.Count(answer => answer.Key.IsLieAgainst(key)) : 0;
    }

    /// <summary>
    /// The exports of an accepted row a confirmation can be asked with: every record of the settled digest, whichever
    /// machine made it. They are the same bytes by their digests, and different blobs.
    /// </summary>
    /// <param name="settled">What the state came to.</param>
    /// <returns>The records, each blob once, the row's own first; none for another verdict, without an export, and for a proof that rests on a native evaluation.</returns>
    public IReadOnlyList<ProofExportBlobData> Exports(ProofRowSettlementData settled)
    {
        if (settled.Verdict != ProofResultWords.ACCEPTED || KeyOf(settled) is not { ExportSha256.Length: > 0 } key || RowOf(settled) is not { Export: { } own } row
            || row.Row.Axioms.Exists(ProofAxioms.IsNative))
            return [];

        return [.. Answers.Where(answer => answer.Key == key).Select(answer => answer.Copy.Check!.Export!).Prepend(own).DistinctBy(export => export.BlobId)];
    }

    #endregion

    #region Tools

    /// <summary>Why the first answers do not stand, when they do not.</summary>
    private string? CauseOfFirst()
    {
        return First.Surplus ? ProofRunWords.SURPLUS
            : First.Groups.Count > 1 ? ProofRowRound.Difference(First.Answers[0].Key, First.Answers.Find(answer => answer.Key != First.Answers[0].Key).Key)
            : First == Repair && First.Answers.Count < ProofFanOut.REPAIRS.Copies ? ProofRunWords.COPIES_SHORT
            : null;
    }

    private string? CauseOfRecheck(ProofRowRound recheck)
    {
        if (recheck.Surplus)
            return ProofRunWords.SURPLUS;

        // Two machines settle it, for the first answer or another; not for an acceptance the first answer was none of.
        var first = First.Groups[0].Key;
        if (recheck.Groups.Count == 1 && recheck.Groups[0].Machines >= ProofRowRound.MAJORITY && (recheck.Groups[0].Key == first || recheck.Groups[0].Key.Verdict != ProofResultWords.ACCEPTED))
            return null;

        var other = recheck.Answers.Find(answer => answer.Key != first);
        return other.Copy != null ? ProofRowRound.Difference(first, other.Key)
            : recheck.Answers.Count < ProofFanOut.RECHECKS.Copies ? ProofRunWords.COPIES_SHORT
            : null;
    }

    /// <summary>No machine gave an answer: the row says how their programs ended, or that no program ran and why.</summary>
    private ProofRowStateData Unanswered()
    {
        if (Ending() is not { Check: { } row } ending)
            return new ProofRowStateData { Status = ProofRunWords.NO_RESULT, Code = (Repair ?? Items).Silence() };

        return new ProofRowStateData
        {
            Status = ProofRunWords.OK,
            First = new ProofRowAnswerData { Verdict = row.Row.Verdict, Execution = row.Row.Execution, Path = row.Row.Path, Copies = 1 },
            Binding = ending.Bound ? ProofRunWords.BOUND : ProofRunWords.UNBOUND
        };
    }

    private ProofLedgerCopyData? Ending()
    {
        return Repair?.Ending() ?? Items.Ending();
    }

    private ProofRowRound Round(ProofRowSettlementData settled)
    {
        return settled.Answer switch
        {
            ProofRowSettlement.RECHECK => Recheck!,
            ProofRowSettlement.DISPUTE => Dispute!,
            _ => First
        };
    }

    #endregion

    #region Properties

    /// <summary>The item's place in the set.</summary>
    public int Index { get; }

    /// <summary>Whether the item has no answer of the first fan-out: it goes out again.</summary>
    public bool NeedsRepair => Items.Answers.Count == 0;

    /// <summary>Why the item had to go out again, in the documents' words.</summary>
    public string RepairReason => Items.Silence();

    /// <summary>
    /// Whether the sample can choose the row: a settled answer, another than an acceptance, on one machine's word.
    /// Told before the re-checks are in, and the same after them.
    /// </summary>
    public bool IsEligible => First.Answers.Count > 0 && CauseOfFirst() == null && First.Groups[0].Machines < ProofRowRound.MAJORITY && ProofSample.ELIGIBLE.Contains(First.Groups[0].Key.Verdict);

    /// <summary>Why three more machines are asked, a word of <see cref="ProofRunWords.DISPUTE_CAUSES"/>; null when the row settles without them.</summary>
    public string? Cause { get; }

    /// <summary>Every answer to the item, of every round, in the rounds' order.</summary>
    public List<(ProofAnswerKey Key, ProofLedgerCopyData Copy)> Answers { get; }

    /// <summary>The answer before any re-check: of the first fan-out, or of the repairs when that brought none.</summary>
    public ProofRowRound First { get; }

    /// <summary>The first fan-out.</summary>
    public ProofRowRound Items { get; }

    /// <summary>The repairs; null when the item was not among them.</summary>
    public ProofRowRound? Repair { get; }

    /// <summary>The re-check; null when the item was not among them.</summary>
    public ProofRowRound? Recheck { get; }

    /// <summary>The third opinions; null when the item was not among them.</summary>
    public ProofRowRound? Dispute { get; }

    #endregion
}
