using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the machines said of a challenge. Its export is the same bytes on every platform, so two equal digests of two
/// machines settle it, and the confirmations are made with those machines' blobs. Two machines are asked. What they do
/// not settle (their digests differ, one of them gave none, or more came than were asked for) goes to three more, and
/// two equal answers of those with no tie settle it. Anything else, one machine alone, three different ones, no export,
/// or a challenge two machines found an error in, settles no export: nothing can be confirmed against it.
/// <para>
/// Each round is judged by its own answers. The copies of one fan-out are on machines of their own, but the machines
/// of the second may be those of the first, and nothing says which they are: an answer of the one counted with an
/// answer of the other could be one machine's word, said twice. So a lie never settles anything without a second
/// machine that tells the same one, in either round.
/// </para>
/// </summary>
internal sealed class ProofChallengeRuling
{
    #region Constructors

    private ProofChallengeRuling(ProofLedgerRecordData first, ProofLedgerRecordData? again)
    {
        var answers = Answered(first);
        var more = again == null ? [] : Answered(again);
        Key = first.Key;
        Answers = [.. answers, .. more];
        IsDisagreed = Answers.Exists(answer => answer.Sha256 != Answers[0].Sha256);

        if (!first.Surplus && answers.Count >= ProofFanOut.CHALLENGES.Copies && answers.TrueForAll(answer => answer.Sha256 == answers[0].Sha256))
        {
            // Two that the platform did not say the packages of may be one machine's, and three more would be no better.
            Settled = answers.Count(answer => answer.Copy.Bound) >= ProofRowSettlement.MACHINES ? answers[0].Sha256 : null;
        }
        else
        {
            IsOpen = true;
            Settled = Majority(more);
        }

        // The blobs of either round that are the settled export, those of the round that settled it first.
        if (!string.IsNullOrEmpty(Settled))
            Agreed = [.. more.Concat(answers).Where(answer => answer.Sha256 == Settled).Select(answer => answer.Copy).DistinctBy(copy => copy.Challenge!.Export!.BlobId)];
    }

    #endregion

    #region Functions

    /// <summary>What the machines said of a challenge.</summary>
    /// <param name="first">Its record of the first round.</param>
    /// <param name="again">Its record of the last one; null when it was not sent again, or that round is not in yet.</param>
    /// <returns>The ruling.</returns>
    public static ProofChallengeRuling Of(ProofLedgerRecordData first, ProofLedgerRecordData? again = null)
    {
        return new ProofChallengeRuling(first, again);
    }

    #endregion

    #region Tools

    private static List<(string Sha256, ProofLedgerCopyData Copy)> Answered(ProofLedgerRecordData record)
    {
        return [.. record.Copies.Where(copy => copy.Challenge!.Execution == ProofResultWords.COMPLETED && (copy.Challenge.Verdict != ProofResultWords.ACCEPTED || copy.Challenge.Export != null))
            .Select(copy => (copy.Challenge!.Export?.Sha256 ?? "", copy))];
    }

    /// <summary>What two machines of a round say and no as many say otherwise; null when there is no such answer.</summary>
    private static string? Majority(List<(string Sha256, ProofLedgerCopyData Copy)> answers)
    {
        var groups = answers.GroupBy(answer => answer.Sha256).OrderByDescending(group => group.Count()).ToList();
        return groups.Count > 0 && groups[0].Count(answer => answer.Copy.Bound) >= ProofRowSettlement.MACHINES && (groups.Count == 1 || groups[1].Count() < groups[0].Count()) ? groups[0].Key : null;
    }

    #endregion

    #region Properties

    /// <summary>The challenge key.</summary>
    public string Key { get; }

    /// <summary>The answers of both rounds: the digest of each export, empty for a challenge that has an error; a machine that could not export it gave none.</summary>
    public List<(string Sha256, ProofLedgerCopyData Copy)> Answers { get; }

    /// <summary>Whether the first round did not settle it: it goes to three more machines.</summary>
    public bool IsOpen { get; }

    /// <summary>What two machines agreed on; null when none did.</summary>
    public string? Settled { get; }

    /// <summary>The copies that made the agreed export, each blob once, those of the round that settled it first; none when nothing was agreed on.</summary>
    public IReadOnlyList<ProofLedgerCopyData> Agreed { get; } = [];

    /// <summary>Whether two machines gave different answers: an alarm, whatever was settled.</summary>
    public bool IsDisagreed { get; }

    /// <summary>The answers that are others than the settled one.</summary>
    public int Lies => Settled == null ? 0 : Answers.Count(answer => answer.Sha256 != Settled);

    #endregion
}
