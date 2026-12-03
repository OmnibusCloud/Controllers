using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rows of checked items, each held to what the node's code (<see cref="ProofCheckRows"/> over
/// <see cref="Check.ProofCheckClassifier"/>) can make of its item under the run's options:
/// <list type="bullet">
/// <item>a verdict stands only beside a program that came to its end, and one that did not leaves no axioms, no
/// heartbeats and no error but the profile's;</item>
/// <item>an accepted item has no error, rests on permitted axioms alone (or on those of a native evaluation, when
/// the run allows them), and only it has an export, which its row and the export's record state alike;</item>
/// <item><c>incomplete</c> rests on <c>sorryAx</c>, <c>axioms_refused</c> on an axiom the run does not permit, and
/// <c>statement_mismatch</c> on permitted ones;</item>
/// <item>an error stands on a line its text has, its message is one a node keeps, and its class is of the
/// list.</item>
/// </list>
/// A row that says the node's own reader refused the item is no row of an item the server took; it is taken as
/// the node's word that it did not work on the item, which is no answer.
/// </summary>
internal sealed class ProofIntakeKindCheck : ProofIntakeKind
{
    #region Constructors

    /// <summary>Makes the rules of a run's item rows.</summary>
    /// <param name="options">The run's options, resolved.</param>
    public ProofIntakeKindCheck(ProofCheckOptionsData options)
        : base(options)
    {
        MaxHeartbeats = options.MaxHeartbeats * ProofIntakeBounds.HEARTBEATS_UNIT * ProofIntakeBounds.HEARTBEATS_OVER;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override IEnumerable<ProofIntakeEntry> Entries(string path, int count)
    {
        foreach (var item in ProofPackageReader.Read<ProofItemData>(path, ProofPackageKind.Items, count, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES))
            yield return new ProofIntakeEntry { Index = item.Index, Id = item.Id, ChallengeLines = Lines(item.Challenge), SolutionLines = Lines(item.Solution) };
    }

    /// <inheritdoc />
    public override (int Index, ProofLedgerCopyData Copy)? Take(byte[] image, string ticket, IReadOnlyDictionary<int, ProofIntakeEntry> entries)
    {
        var taken = Decode<ProofCheckRowData>(image);
        if (taken.Row is not { } row || !entries.TryGetValue(row.Index, out var entry) || !string.Equals(row.Ticket, ticket, StringComparison.Ordinal)
            || !string.Equals(row.Id, entry.Id, StringComparison.Ordinal) || !Holds(row, taken.Export, entry))
            return null;

        // When and where it was made is nothing the run's ledger holds; the id is the set's.
        row.Ticket = "";
        row.Id = "";
        row.Seconds = null;

        return (row.Index, new ProofLedgerCopyData { Check = taken });
    }

    /// <inheritdoc />
    public override string ExecutionOf(ProofLedgerCopyData copy)
    {
        return copy.Check!.Row.Execution;
    }

    /// <inheritdoc />
    public override long ExportedBytes(ProofLedgerCopyData copy)
    {
        return copy.Check!.Export?.BlobBytes ?? 0;
    }

    #endregion

    #region Tools

    private bool Holds(ProofResultData row, ProofExportBlobData? export, ProofIntakeEntry entry)
    {
        if (!ProofRowTexts.AreAxioms(row.Axioms) || row.Errors < 0 || row.Seconds is { } seconds && !IsSeconds(seconds) || row.Heartbeats is { } heartbeats && (heartbeats < 0 || heartbeats > MaxHeartbeats))
            return false;

        if (row.ErrorKind is not { Length: 0 } && !Has(ProofResultWords.ERROR_KINDS, row.ErrorKind))
            return false;

        if (!Has(ProofResultWords.PATHS, row.Path) || !HoldsExport(row, export))
            return false;

        return row.Status switch
        {
            ProofRunWords.OK => row.Code is { Length: 0 } && (row.Execution == ProofResultWords.COMPLETED ? HoldsVerdict(row, entry) : HoldsFailure(row, entry)),
            ProofRunWords.REFUSED => HoldsRefusal(row),
            _ => false
        };
    }

    /// <summary>An export stands beside an accepted item alone, and the row states what the export's record does.</summary>
    private static bool HoldsExport(ProofResultData row, ProofExportBlobData? export)
    {
        return export == null
            ? row.ExportSha256 == null && row.ExportBytes == null
            : row.Verdict == ProofResultWords.ACCEPTED && ProofExportDelivery.IsWellFormed(export) && string.Equals(row.ExportSha256, export.Sha256, StringComparison.Ordinal) && row.ExportBytes == export.Bytes;
    }

    /// <summary>A node's own reader refused the item: a code of the items' rules, and nothing of a run.</summary>
    private static bool HoldsRefusal(ProofResultData row)
    {
        return Has(ProofRunRefusals.SANITIZER_CODES, row.Code) && row.Verdict == ProofResultWords.NONE && row.Execution == ProofResultWords.NONE && row.Path == ProofResultWords.NONE
               && row.Error == null && row.ErrorKind.Length == 0 && row.Errors == 0 && row.Axioms.Count == 0 && row.Heartbeats == null && row.Seconds == null;
    }

    /// <summary>A program that did not come to its end: no verdict, nothing measured; no process at all only when none could be had.</summary>
    private static bool HoldsFailure(ProofResultData row, ProofIntakeEntry entry)
    {
        var unavailable = row.Execution == ProofResultWords.UNAVAILABLE;
        if (!unavailable && (row.Execution == ProofResultWords.NONE || !Has(ProofResultWords.ROW_EXECUTIONS, row.Execution)))
            return false;

        if (row.Verdict != ProofResultWords.UNDETERMINED || row.Axioms.Count > 0 || row.Heartbeats != null || (row.Path == ProofResultWords.NONE && !unavailable))
            return false;

        // Only a profile that did not load is told by an error: its first one, on an import.
        return unavailable ? HoldsError(row, entry.SolutionLines) : row.Error == null && row.ErrorKind.Length == 0;
    }

    /// <summary>A verdict and what it rests on.</summary>
    private bool HoldsVerdict(ProofResultData row, ProofIntakeEntry entry)
    {
        if (row.Path == ProofResultWords.NONE)
            return false;

        var clean = row.Errors == 0 && row.Error == null && row.ErrorKind.Length == 0;
        var sorry = row.Axioms.Contains(ProofAxioms.SORRY, StringComparer.Ordinal);
        switch (row.Verdict)
        {
            case ProofResultWords.ACCEPTED:
            case ProofResultWords.STATEMENT_MISMATCH:
                return clean && !sorry && row.Axioms.TrueForAll(IsPermitted);
            case ProofResultWords.INCOMPLETE:
                return clean && sorry;
            case ProofResultWords.AXIOMS_REFUSED:
                return clean && !sorry && !row.Axioms.TrueForAll(IsPermitted);
            case ProofResultWords.REJECTED:
            case ProofResultWords.CHALLENGE_ERROR:
            case ProofResultWords.BUDGET:
                return (row.Verdict != ProofResultWords.BUDGET || row.Errors > 0) && HoldsError(row, row.Verdict == ProofResultWords.CHALLENGE_ERROR ? entry.ChallengeLines : entry.SolutionLines)
                                                                                 && (row.Errors > 0 || (row.Error == null && row.ErrorKind.Length == 0));
            default:
                return false;
        }
    }

    /// <summary>The first error: none, or one with its class, on a line of its text, with the message of it as a node keeps one.</summary>
    private static bool HoldsError(ProofResultData row, int lines)
    {
        return row.Error is not { } error
               || (error.Line >= 1 && error.Line <= lines && error.Column >= 0 && error.Message is { Length: > 0 } && ProofRowTexts.IsMessage(error.Message) && row.ErrorKind.Length > 0);
    }

    private bool IsPermitted(string axiom)
    {
        return Policy.Set.Contains(axiom) || (Options.AllowNative && ProofConfirmPolicy.IsNative(axiom));
    }

    /// <summary>The most lines a text can have, however its ends are written.</summary>
    private static int Lines(string text)
    {
        return 1 + text.AsSpan().Count('\n') + text.AsSpan().Count('\r');
    }

    #endregion

    #region Properties

    private long MaxHeartbeats { get; }

    #endregion
}
