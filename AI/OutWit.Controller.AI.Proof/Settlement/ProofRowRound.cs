using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What one fan-out brought for one item: the answers (rows whose program came to its end; another row is no
/// answer), how the machines that gave none ended, and what the answers say together. They are compared by their
/// key alone (<see cref="ProofAnswerKey"/>).
/// </summary>
internal sealed class ProofRowRound
{
    #region Constants

    /// <summary>The equal answers that settle a row: as many machines, so as many of them bound.</summary>
    public const int MAJORITY = ProofRowSettlement.MACHINES;

    /// <summary>How a program that ran can have ended without an answer, in the documents' order.</summary>
    private static readonly List<string> ENDINGS = [ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.CRASHED, ProofResultWords.CANCELLED];

    #endregion

    #region Constructors

    private ProofRowRound(ProofLedgerRecordData record)
    {
        Surplus = record.Surplus;
        Rows = record.Copies;
        Answers = [.. record.Copies.Where(copy => copy.Check!.Row.Execution == ProofResultWords.COMPLETED).Select(copy => (ProofAnswerKey.Of(copy.Check!.Row), copy))];
        Groups = [.. Answers.GroupBy(answer => answer.Key).Select(group => (group.Key, Count: group.Count(), Machines: group.Count(answer => answer.Copy.Bound))).OrderByDescending(group => group.Count)];

        // Nothing contradicts anything when every pair can be right; then the answer with an export stands for all.
        var agree = Answers.Count > 0 && Groups.TrueForAll(group => !group.Key.Contradicts(Groups[0].Key) && Groups.TrueForAll(other => !group.Key.Contradicts(other.Key)));
        Common = agree ? Groups.OrderByDescending(group => group.Key.ExportSha256.Length).First().Key : null;
        Fate = record.Fate;
        Package = record.Package;
    }

    #endregion

    #region Functions

    /// <summary>What a fan-out brought for an item.</summary>
    /// <param name="record">Its record in the run's ledger; null when the fan-out did not ask for the item.</param>
    /// <returns>The round; null without a record.</returns>
    public static ProofRowRound? Of(ProofLedgerRecordData? record)
    {
        return record == null ? null : new ProofRowRound(record);
    }

    /// <summary>What makes two answers differ, as the documents word it.</summary>
    /// <param name="one">The key of the one.</param>
    /// <param name="other">The key of the other.</param>
    /// <returns>A word of <see cref="ProofRunWords.DISPUTE_CAUSES"/>; null for equal answers.</returns>
    public static string? Difference(ProofAnswerKey one, ProofAnswerKey other)
    {
        return one.Verdict != other.Verdict ? ProofRunWords.OUTCOMES_DIFFER
            : one.Axioms != other.Axioms ? ProofRunWords.AUDIT_DIFFERS
            : one.ExportSha256 != other.ExportSha256 ? ProofRunWords.DIGESTS_DIFFER
            : null;
    }

    /// <summary>The row an answer is written from: the first with the key, in the ledger's order, which is one of their content.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The row; null when the round has no such answer.</returns>
    public ProofCheckRowData? RowOf(ProofAnswerKey key)
    {
        return Answers.Find(answer => answer.Key == key).Copy?.Check;
    }

    /// <summary>The round as the settlement of a row reads it: its common answer, or that there is none.</summary>
    /// <returns>The answer.</returns>
    public ProofRowAnswerData Answer()
    {
        return Common is { } key
            ? Answer(key, Answers.Count, Groups.Count == 1 ? Groups[0].Machines : 0, "")
            : new ProofRowAnswerData { Copies = Answers.Count };
    }

    /// <summary>
    /// The round as the last one of a row: settled by two equal answers of two machines with no tie, or why it is not.
    /// </summary>
    /// <returns>The answer with its outcome.</returns>
    public ProofRowAnswerData Dispute()
    {
        var most = Groups.Count > 0 ? Groups[0].Count : 0;
        var next = Groups.Count > 1 ? Groups[1].Count : 0;
        if (most >= MAJORITY && most > next && Groups[0].Machines >= MAJORITY)
            return Answer(Groups[0].Key, most, Groups[0].Machines, ProofRunWords.RESOLVED);

        var standing = Answer();
        standing.Dispute = Answers.Count < MAJORITY ? ProofRunWords.TOO_FEW_COPIES : most < MAJORITY || most == next ? ProofRunWords.NO_MAJORITY : ProofRunWords.SURPLUS_COPIES;
        return standing;
    }

    /// <summary>
    /// How the machines of a round without an answer ended, when a program ran: the ending most of them had, of
    /// equal ones the first of the documents' list.
    /// </summary>
    /// <returns>A copy that ended so; null when no program ran.</returns>
    public ProofLedgerCopyData? Ending()
    {
        return Rows.Where(copy => Place(copy) >= 0)
            .GroupBy(Place)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Select(group => group.First())
            .FirstOrDefault();
    }

    /// <summary>Why a round brought no answer, as the machines, or the server about them, said it.</summary>
    /// <returns>A word of <see cref="ProofRunRefusals.NO_RESULT_CODES"/>.</returns>
    public string Silence()
    {
        if (Fate.Length > 0)
            return Fate;

        // As many rows came as were asked for, and none is an answer.
        return Rows.Exists(copy => copy.Check!.Row.Status == ProofRunWords.REFUSED) ? ProofRunRefusals.NODE_REFUSED
            : Rows.Exists(copy => copy.Check!.Row.Execution == ProofResultWords.UNAVAILABLE) ? ProofResultWords.TOOLCHAIN_UNAVAILABLE
            : Rows.Exists(copy => copy.Check!.Row.Execution == ProofResultWords.CANCELLED) ? ProofResultWords.CANCELLED
            : ProofRunRefusals.NO_ANSWER;
    }

    #endregion

    #region Tools

    private ProofRowAnswerData Answer(ProofAnswerKey key, int copies, int machines, string outcome)
    {
        var row = RowOf(key)!.Row;
        return new ProofRowAnswerData
        {
            Verdict = row.Verdict,
            Execution = row.Execution,
            Path = row.Path,
            Copies = copies,
            Machines = machines,
            Dispute = outcome,
            Axioms = [.. row.Axioms],
            ExportSha256 = key.ExportSha256
        };
    }

    /// <summary>The place of a row's ending among <see cref="ENDINGS"/>; below 0 when its program came to its end or never ran.</summary>
    private static int Place(ProofLedgerCopyData copy)
    {
        return ENDINGS.IndexOf(copy.Check!.Row.Execution);
    }

    #endregion

    #region Properties

    /// <summary>The answers, in the ledger's order.</summary>
    public List<(ProofAnswerKey Key, ProofLedgerCopyData Copy)> Answers { get; }

    /// <summary>What the answers say, the most given first: the key, how many gave it, and how many of those are machines of their own.</summary>
    public List<(ProofAnswerKey Key, int Count, int Machines)> Groups { get; }

    /// <summary>What every answer says, when none contradicts another; null otherwise, and without an answer.</summary>
    public ProofAnswerKey? Common { get; }

    /// <summary>Whether more answers came than were asked for: which of them are the machines' cannot be told.</summary>
    public bool Surplus { get; }

    /// <summary>The place of the item's package in its fan-out.</summary>
    public int Package { get; }

    private List<ProofLedgerCopyData> Rows { get; }

    private string Fate { get; }

    #endregion
}
