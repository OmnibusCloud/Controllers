using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rows of exported challenges, each held to what the node's code (<see cref="ProofPackageTaskChallenge"/>)
/// can make of its entry: the entry's key and the export key of the run's policy, an export only beside a
/// challenge that elaborated, an error only beside one that did not.
/// </summary>
internal sealed class ProofIntakeKindChallenge : ProofIntakeKind
{
    #region Constructors

    /// <summary>Makes the rules of a run's challenge rows.</summary>
    /// <param name="options">The run's options, resolved.</param>
    public ProofIntakeKindChallenge(ProofCheckOptionsData options)
        : base(options)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override IEnumerable<ProofIntakeEntry> Entries(string path, int count)
    {
        foreach (var challenge in ProofPackageReader.Read<ProofChallengeEntryData>(path, ProofPackageKind.Challenges, count, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES))
            yield return new ProofIntakeEntry { Index = challenge.Index, Key = challenge.Key };
    }

    /// <inheritdoc />
    public override (int Index, ProofLedgerCopyData Copy)? Take(byte[] image, string ticket, IReadOnlyDictionary<int, ProofIntakeEntry> entries)
    {
        var row = Decode<ProofChallengeRowData>(image);
        if (!entries.TryGetValue(row.Index, out var entry) || !string.Equals(row.Ticket, ticket, StringComparison.Ordinal) || !string.Equals(row.Key, entry.Key, StringComparison.Ordinal)
            || !string.Equals(row.ExportKey, Policy.ChallengeExportKey(entry.Key), StringComparison.Ordinal) || !Holds(row))
            return null;

        // The key and the export key are the entry's; when and where it was made is nothing the run's ledger holds.
        row.Ticket = "";
        row.Key = "";
        row.ExportKey = "";
        row.Seconds = 0;
        row.PeakBytes = 0;

        return (row.Index, new ProofLedgerCopyData { Challenge = row });
    }

    /// <inheritdoc />
    public override string ExecutionOf(ProofLedgerCopyData copy)
    {
        return copy.Challenge!.Execution;
    }

    /// <inheritdoc />
    public override long ExportedBytes(ProofLedgerCopyData copy)
    {
        return copy.Challenge!.Export?.BlobBytes ?? 0;
    }

    #endregion

    #region Tools

    private static bool Holds(ProofChallengeRowData row)
    {
        if (row.Errors < 0 || row.PeakBytes < 0 || !IsSeconds(row.Seconds) || !ProofRowTexts.IsMessage(row.Message))
            return false;

        return row.Verdict switch
        {
            // It elaborated; that its export could not be made or sent is the machine's matter.
            ProofResultWords.ACCEPTED => row.Execution == ProofResultWords.COMPLETED && row.Errors == 0 && row.Message.Length == 0 && (row.Export == null || ProofExportDelivery.IsWellFormed(row.Export)),
            ProofResultWords.CHALLENGE_ERROR => row.Execution == ProofResultWords.COMPLETED && row.Errors > 0 && row.Export == null,
            ProofResultWords.UNDETERMINED => row.Execution != ProofResultWords.COMPLETED && row.Execution != ProofResultWords.NONE && row.Export == null
                                                                                       && (row.Execution == ProofResultWords.UNAVAILABLE || Has(ProofResultWords.ROW_EXECUTIONS, row.Execution)),
            _ => false
        };
    }

    #endregion
}
