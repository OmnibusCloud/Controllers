using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What three machines said of a challenge. Its export is the same bytes on every platform, so two equal digests of
/// two machines settle it, and the confirmations are made with those machines' blobs. Anything else, one machine
/// alone, three different ones, no export, or a challenge two machines found an error in, settles no export: nothing
/// can be confirmed against it.
/// </summary>
internal sealed class ProofChallengeRuling
{
    #region Constructors

    private ProofChallengeRuling(ProofLedgerRecordData record)
    {
        Key = record.Key;
        Answers = [.. record.Copies.Where(copy => copy.Challenge!.Execution == ProofResultWords.COMPLETED && (copy.Challenge.Verdict != ProofResultWords.ACCEPTED || copy.Challenge.Export != null))
            .Select(copy => (copy.Challenge!.Export?.Sha256 ?? "", copy))];

        var groups = Answers.GroupBy(answer => answer.Sha256).OrderByDescending(group => group.Count()).ToList();
        IsDisagreed = groups.Count > 1;
        if (groups.Count == 0 || groups[0].Count(answer => answer.Copy.Bound) < ProofRowSettlement.MACHINES || (groups.Count > 1 && groups[1].Count() == groups[0].Count()))
            return;

        Settled = groups[0].Key;
        Exports = Settled.Length == 0 ? [] : [.. groups[0].Select(answer => answer.Copy.Challenge!.Export!).DistinctBy(export => export.BlobId)];
    }

    #endregion

    #region Functions

    /// <summary>What the machines said of a challenge.</summary>
    /// <param name="record">Its record.</param>
    /// <returns>The ruling.</returns>
    public static ProofChallengeRuling Of(ProofLedgerRecordData record)
    {
        return new ProofChallengeRuling(record);
    }

    #endregion

    #region Properties

    /// <summary>The challenge key.</summary>
    public string Key { get; }

    /// <summary>The answers: the digest of each export, empty for a challenge that has an error; a machine that could not export it gave none.</summary>
    public List<(string Sha256, ProofLedgerCopyData Copy)> Answers { get; }

    /// <summary>What two machines agreed on; null when none did.</summary>
    public string? Settled { get; }

    /// <summary>The agreed export's records, each blob once, in the ledger's order; none when nothing was agreed on.</summary>
    public IReadOnlyList<ProofExportBlobData> Exports { get; } = [];

    /// <summary>Whether two machines gave different answers: an alarm, whatever was settled.</summary>
    public bool IsDisagreed { get; }

    /// <summary>The answers that are others than the settled one.</summary>
    public int Lies => Settled == null ? 0 : Answers.Count(answer => answer.Sha256 != Settled);

    #endregion
}
