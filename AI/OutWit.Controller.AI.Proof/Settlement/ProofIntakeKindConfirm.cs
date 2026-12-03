using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rows of confirmations, each held to what the node's code (<see cref="Node.ProofPackageTaskConfirm"/>) can
/// make of its entry: the entry's key; an answer only of a comparator that came to its end, with the digests of
/// the two exports that were asked; or why the input was not taken, which is no answer. The comparator's message
/// says nothing a document carries, and is not kept.
/// </summary>
internal sealed class ProofIntakeKindConfirm : ProofIntakeKind
{
    #region Constants

    /// <summary>
    /// Why an input is not taken that has to do with the two records alone: the blobs are not there, or are not
    /// what their records state. Another pair of records of the same exports can be taken.
    /// </summary>
    public static readonly IReadOnlyList<string> RECORDS =
    [
        ProofResultWords.PACKAGE_MISMATCH, ProofResultWords.PACKAGE_HASH_MISMATCH, ProofResultWords.PACKAGE_UNREADABLE, ProofRunRefusals.EXPORT_SIZE_MISMATCH,
        ProofRunRefusals.EXPORT_DIGEST_MISMATCH, ProofResultWords.DOWNLOAD_FAILED
    ];

    /// <summary>Why an input is not taken: the records, a machine that cannot hold the comparator, or what the pre-check finds in the item's export.</summary>
    public static readonly IReadOnlyList<string> REFUSALS = [.. RECORDS, ProofResultWords.MEMORY_INSUFFICIENT, .. ProofRunRefusals.PRECHECK_CODES];

    private static readonly IReadOnlyList<string> FAILURES =
        [ProofResultWords.UNSUPPORTED, ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.CRASHED, ProofResultWords.CANCELLED];

    #endregion

    #region Constructors

    /// <summary>Makes the rules of a run's confirmation rows.</summary>
    /// <param name="options">The run's options, resolved.</param>
    public ProofIntakeKindConfirm(ProofCheckOptionsData options)
        : base(options)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override IEnumerable<ProofIntakeEntry> Entries(string path, int count)
    {
        foreach (var asked in ProofPackageReader.Read<ProofConfirmEntryData>(path, ProofPackageKind.Confirmations, count, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES))
            yield return new ProofIntakeEntry { Index = asked.Index, Key = asked.Key, Asked = asked };
    }

    /// <inheritdoc />
    public override (int Index, ProofLedgerCopyData Copy)? Take(byte[] image, string ticket, IReadOnlyDictionary<int, ProofIntakeEntry> entries)
    {
        var row = Decode<ProofConfirmRowData>(image);
        if (!entries.TryGetValue(row.Index, out var entry) || !string.Equals(row.Ticket, ticket, StringComparison.Ordinal) || !string.Equals(row.Key, entry.Key, StringComparison.Ordinal)
            || !Holds(row, entry.Asked!))
            return null;

        // The key and the digests are the entry's; when and where it was made is nothing the run's ledger holds.
        row.Ticket = "";
        row.Key = "";
        row.Message = "";
        row.SolutionSha256 = "";
        row.ChallengeSha256 = "";
        row.Seconds = 0;
        row.PeakBytes = 0;

        return (row.Index, new ProofLedgerCopyData { Confirm = row });
    }

    /// <inheritdoc />
    public override string ExecutionOf(ProofLedgerCopyData copy)
    {
        return copy.Confirm!.Execution;
    }

    /// <inheritdoc />
    public override long ExportedBytes(ProofLedgerCopyData copy)
    {
        return 0;
    }

    #endregion

    #region Tools

    private static bool Holds(ProofConfirmRowData row, ProofConfirmEntryData asked)
    {
        if (row.PeakBytes < 0 || !IsSeconds(row.Seconds) || !ProofRowTexts.IsMessage(row.Message) || !IsDigest(row.SolutionSha256) || !IsDigest(row.ChallengeSha256))
            return false;

        // Why the input was not taken: no comparator ran, and nothing was answered.
        if (row.Refusal is not { Length: 0 })
            return Has(REFUSALS, row.Refusal) && row.Execution == ProofResultWords.NONE && row.Outcome == ProofResultWords.UNDETERMINED && row.Result is { Length: 0 };

        if (row.Execution != ProofResultWords.COMPLETED)
            return Has(FAILURES, row.Execution) && row.Outcome == ProofResultWords.UNDETERMINED && row.Result is { Length: 0 };

        // An answer is about the two exports that were asked, and no others.
        return string.Equals(row.SolutionSha256, asked.Solution.Sha256, StringComparison.Ordinal) && string.Equals(row.ChallengeSha256, asked.Challenge.Sha256, StringComparison.Ordinal)
               && (row.Outcome == ProofResultWords.ACCEPTED
                   ? row.Result == ProofRunWords.CONFIRMED
                   : row.Result == ProofRunWords.REFUSED && Has(ProofRunWords.CONFIRMATION_CODES, row.Outcome));
    }

    private static bool IsDigest(string? digest)
    {
        return digest is { Length: 0 } || ProofPackageCodec.IsDigest(digest);
    }

    #endregion
}
