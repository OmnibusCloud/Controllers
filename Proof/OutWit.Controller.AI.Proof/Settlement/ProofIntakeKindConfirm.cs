using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rows of confirmations, each held to what the node's code (<see cref="Node.ProofPackageTaskConfirm"/>) can
/// make of its entry: the entry's key; an answer only of a comparator that came to its end, with the digests of
/// the two exports that were asked; or why the input was not taken. That is no answer when it has to do with the
/// blobs or the machine, and a refusal of the export when the pre-check refused it (<see cref="CONTRADICTIONS"/>).
/// The comparator's message says nothing a document carries, and is not kept.
/// </summary>
internal sealed class ProofIntakeKindConfirm : ProofIntakeKind
{
    #region Constants

    /// <summary>
    /// What a confirmation says of an export the pre-check refused: the export does not hold the challenge's theorem
    /// as an export of the toolchain's exporter holds it, as the comparator says of an export that lacks the theorem.
    /// </summary>
    public const string CONTRADICTED = ProofResultWords.STATEMENT_MISMATCH;

    /// <summary>
    /// Why an input is not taken that has to do with the two records alone: the blobs are not there, or are not
    /// what their records state. Another pair of records of the same exports can be taken.
    /// </summary>
    public static readonly IReadOnlyList<string> RECORDS =
    [
        ProofResultWords.PACKAGE_MISMATCH, ProofResultWords.PACKAGE_HASH_MISMATCH, ProofResultWords.PACKAGE_UNREADABLE, ProofRunRefusals.EXPORT_SIZE_MISMATCH,
        ProofRunRefusals.EXPORT_DIGEST_MISMATCH, ProofResultWords.DOWNLOAD_FAILED
    ];

    /// <summary>
    /// Why an input is not taken that speaks against the acceptance it was asked about: the structural pre-check
    /// refused the candidate's export, with any of its codes. The checker ran the same pre-check over the same bytes
    /// before it returned them, and returns an export only when it passed (<see cref="Lean.ProofLeanExport"/>): with
    /// the same limits, the same size, the same theorem (the challenge's name, which the item's report names) and the
    /// same Lean (the one its run reports, the pinned one on the toolchain the profile pins). The bytes here are those
    /// its row states, held to their size and SHA-256 before the pre-check reads them, and the pre-check's verdict is a
    /// function of the bytes and of those expectations alone. So an honest checker's export never meets one of these:
    /// the confirmation is the machine's answer, and it refuses the export (<see cref="CONTRADICTED"/>).
    /// </summary>
    public static readonly IReadOnlyList<string> CONTRADICTIONS = ProofRunRefusals.PRECHECK_CODES;

    /// <summary>
    /// Why an input is not taken: the records, a machine that cannot hold the comparator, or what the pre-check finds
    /// in the item's export. Only the last is an answer.
    /// </summary>
    public static readonly IReadOnlyList<string> REFUSALS = [.. RECORDS, ProofResultWords.MEMORY_INSUFFICIENT, .. CONTRADICTIONS];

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
    public override bool IsAnswer(ProofLedgerCopyData copy)
    {
        return AnswerOf(copy.Confirm!) != null;
    }

    /// <summary>
    /// What a taken row answers: the comparator's result, with its outcome for a refusal; a refusal,
    /// <see cref="CONTRADICTED"/>, for an export the pre-check refused; nothing for any other input that was not
    /// taken, and for a comparator that did not come to its end.
    /// </summary>
    /// <param name="row">The row, as the intake took it.</param>
    /// <returns>The result and the code (empty unless refused); null for no answer.</returns>
    public static (string Result, string Code)? AnswerOf(ProofConfirmRowData row)
    {
        if (row.Result.Length > 0)
            return (row.Result, row.Result == ProofRunWords.REFUSED ? row.Outcome : "");

        return IsContradiction(row) ? (ProofRunWords.REFUSED, CONTRADICTED) : null;
    }

    /// <summary>Whether a taken row is a refusal of the export at the pre-check (<see cref="CONTRADICTIONS"/>).</summary>
    /// <param name="row">The row, as the intake took it.</param>
    /// <returns>True for such a refusal.</returns>
    public static bool IsContradiction(ProofConfirmRowData row)
    {
        return row.Result.Length == 0 && Has(CONTRADICTIONS, row.Refusal);
    }

    /// <inheritdoc />
    public override ProofExportBlobData? ExportOf(ProofLedgerCopyData copy)
    {
        return null;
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
