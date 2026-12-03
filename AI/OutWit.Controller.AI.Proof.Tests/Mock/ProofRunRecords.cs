using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The records of a run's ledger written short, so that a table of them reads as the rules it tests: the answers to
/// one entry in one fan-out, separated by blanks.
/// <list type="table">
/// <item>An item: <c>r</c> rejected, <c>i</c> incomplete, <c>I</c> incomplete with other axioms, <c>x</c> axioms
/// refused, <c>s</c> statement mismatch, <c>c</c> challenge error, <c>b</c> budget; <c>a1</c>, <c>a2</c> accepted with
/// that export, <c>a-</c> without one, <c>n1</c> accepted on a native evaluation; <c>t</c> timeout, <c>m</c> memory cap,
/// <c>k</c> cancelled, <c>u</c> Lean could not be had, <c>f</c> refused by the node's reader.</item>
/// <item>A challenge: <c>e1</c>, <c>e2</c> that export, <c>e-</c> none made, <c>c</c> challenge error, <c>t</c> timeout.</item>
/// <item>A confirmation: <c>y</c> confirmed, <c>s</c>, <c>x</c>, <c>k</c> refused (statement, axioms, kernel), <c>t</c>
/// timeout, <c>d</c> the blob is not what its record states, <c>w</c> the machine has not the memory, <c>j</c> the
/// pre-check refused the export.</item>
/// <item>Any: a <c>?</c> behind an answer: the platform did not say its package; <c>+</c>: more came than were asked
/// for; <c>!word</c>: what was said of the package.</item>
/// </list>
/// </summary>
internal static class ProofRunRecords
{
    #region Constants

    private static readonly ProofItemData ITEM = new() { Index = 0, Id = "item" };

    private static readonly ProofChallengeEntryData CHALLENGE = new() { Index = 0, Key = ProofRunRows.Digest("key") };

    private static readonly ProofConfirmEntryData CONFIRMATION = new() { Index = 0, Key = ProofRunRows.Digest("confirmation"), Solution = ProofRunRows.Export("item"), Challenge = ProofRunRows.Export("challenge") };

    #endregion

    #region Functions

    /// <summary>The record of an item.</summary>
    /// <param name="answers">Its answers; null: the fan-out did not ask for it.</param>
    /// <param name="index">Its index.</param>
    /// <returns>The record.</returns>
    public static ProofLedgerRecordData? Item(string? answers, int index = 0)
    {
        return Record(answers, index, word => new ProofLedgerCopyData { Check = Check(word) });
    }

    /// <summary>The record of a challenge.</summary>
    /// <param name="answers">Its answers.</param>
    /// <returns>The record.</returns>
    public static ProofLedgerRecordData Challenge(string answers)
    {
        var record = Record(answers, 0, word => new ProofLedgerCopyData { Challenge = Challenge(word, CHALLENGE) })!;
        record.Key = CHALLENGE.Key;
        return record;
    }

    /// <summary>The record of a confirmation.</summary>
    /// <param name="answers">Its answers.</param>
    /// <returns>The record.</returns>
    public static ProofLedgerRecordData Confirm(string answers)
    {
        var record = Record(answers, 0, word => new ProofLedgerCopyData { Confirm = Confirm(word, CONFIRMATION) })!;
        record.Key = CONFIRMATION.Key;
        record.Asked = CONFIRMATION;
        return record;
    }

    /// <summary>An item's row.</summary>
    /// <param name="word">The word.</param>
    /// <param name="item">The item; null: one.</param>
    /// <param name="ticket">The package's ticket.</param>
    /// <returns>The row.</returns>
    public static ProofCheckRowData Check(string word, ProofItemData? item = null, string ticket = "")
    {
        item ??= ITEM;
        return word switch
        {
            "r" => ProofRunRows.Check(ticket, item, ProofResultWords.REJECTED),
            "i" => ProofRunRows.Check(ticket, item, ProofResultWords.INCOMPLETE),
            "I" => ProofRunRows.Check(ticket, item, ProofResultWords.INCOMPLETE, axioms: ["Quot.sound", ProofAxioms.SORRY]),
            "x" => ProofRunRows.Check(ticket, item, ProofResultWords.AXIOMS_REFUSED),
            "s" => ProofRunRows.Check(ticket, item, ProofResultWords.STATEMENT_MISMATCH),
            "c" => ProofRunRows.Check(ticket, item, ProofResultWords.CHALLENGE_ERROR),
            "b" => ProofRunRows.Check(ticket, item, ProofResultWords.BUDGET),
            "t" => ProofRunRows.Check(ticket, item, execution: ProofResultWords.TIMEOUT),
            "m" => ProofRunRows.Check(ticket, item, execution: ProofResultWords.MEMORY_CAP),
            "k" => ProofRunRows.Check(ticket, item, execution: ProofResultWords.CANCELLED),
            "u" => ProofRunRows.Check(ticket, item, execution: ProofResultWords.UNAVAILABLE),
            "f" => Refused(ticket, item),
            "a-" => ProofRunRows.Check(ticket, item, what: ""),
            ['a', .. var export] => ProofRunRows.Check(ticket, item, what: $"export {export}"),
            ['n', .. var export] => ProofRunRows.Check(ticket, item, what: $"export {export}", axioms: ProofRunRows.NATIVE),
            _ => throw new ArgumentException($"'{word}' is no answer to an item", nameof(word))
        };
    }

    /// <summary>A challenge's row.</summary>
    /// <param name="word">The word.</param>
    /// <param name="entry">The challenge.</param>
    /// <param name="ticket">The package's ticket.</param>
    /// <param name="options">The run's options; null: the defaults.</param>
    /// <returns>The row.</returns>
    public static ProofChallengeRowData Challenge(string word, ProofChallengeEntryData entry, string ticket = "", ProofCheckOptionsData? options = null)
    {
        return word switch
        {
            "c" => ProofRunRows.Challenge(ticket, entry, ProofResultWords.CHALLENGE_ERROR, options: options),
            "t" => ProofRunRows.Challenge(ticket, entry, execution: ProofResultWords.TIMEOUT, options: options),
            "e-" => ProofRunRows.Challenge(ticket, entry, what: "", options: options),
            ['e', .. var export] => ProofRunRows.Challenge(ticket, entry, what: $"challenge {export}", options: options),
            _ => throw new ArgumentException($"'{word}' is no answer to a challenge", nameof(word))
        };
    }

    /// <summary>A confirmation's row.</summary>
    /// <param name="word">The word.</param>
    /// <param name="entry">The confirmation.</param>
    /// <param name="ticket">The package's ticket.</param>
    /// <returns>The row.</returns>
    public static ProofConfirmRowData Confirm(string word, ProofConfirmEntryData entry, string ticket = "")
    {
        return word switch
        {
            "y" => ProofRunRows.Confirm(ticket, entry),
            "s" => ProofRunRows.Confirm(ticket, entry, ProofResultWords.STATEMENT_MISMATCH),
            "x" => ProofRunRows.Confirm(ticket, entry, ProofResultWords.AXIOMS_REFUSED),
            "k" => ProofRunRows.Confirm(ticket, entry, ProofResultWords.KERNEL_REJECTED),
            "t" => ProofRunRows.Confirm(ticket, entry, execution: ProofResultWords.TIMEOUT),
            "d" => ProofRunRows.Confirm(ticket, entry, refusal: ProofRunRefusals.EXPORT_DIGEST_MISMATCH),
            "w" => ProofRunRows.Confirm(ticket, entry, refusal: ProofResultWords.MEMORY_INSUFFICIENT),
            "j" => ProofRunRows.Confirm(ticket, entry, refusal: ProofRunRefusals.PRECHECK_CODES[0]),
            _ => throw new ArgumentException($"'{word}' is no answer to a confirmation", nameof(word))
        };
    }

    #endregion

    #region Tools

    private static ProofLedgerRecordData? Record(string? answers, int index, Func<string, ProofLedgerCopyData> copy)
    {
        if (answers == null)
            return null;

        var record = new ProofLedgerRecordData { Index = index };
        foreach (var word in answers.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word == "+")
                record.Surplus = true;
            else if (word[0] == '!')
                record.Fate = word[1..];
            else
            {
                var made = copy(word.TrimEnd('?'));
                made.Bound = !word.EndsWith('?');
                record.Copies.Add(made);
            }
        }

        return record;
    }

    private static ProofCheckRowData Refused(string ticket, ProofItemData item)
    {
        var row = ProofRunRows.Check(ticket, item, execution: ProofResultWords.UNAVAILABLE);
        row.Row.Status = ProofRunWords.REFUSED;
        row.Row.Code = "command_not_allowed";
        row.Row.Verdict = ProofResultWords.NONE;
        row.Row.Execution = ProofResultWords.NONE;
        return row;
    }

    #endregion
}
