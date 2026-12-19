using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// What a run makes of one activity's rows for the next one: the challenges of its items, each key once, and
/// the confirmations of the accepted items whose challenges were exported.
/// </summary>
internal static class ProofNodeChain
{
    #region Functions

    /// <summary>The challenge key of an item.</summary>
    /// <param name="item">The item.</param>
    /// <returns>The key; empty when the sanitizer refuses its challenge or an <c>open</c> entry.</returns>
    public static string KeyOf(ProofItemData item)
    {
        var challenge = ProofLangSanitizer.Challenge(item.Challenge);
        var open = item.Open.Select(ProofLangSanitizer.Open).ToList();
        return challenge.IsAccepted && open.All(entry => entry.IsAccepted)
            ? ProofChallengeExport.Key(ProofProfilePins.MANIFEST_SHA256, challenge.Value, [.. open.Select(entry => entry.Value!)])
            : "";
    }

    /// <summary>The challenges of items, each key once.</summary>
    /// <param name="items">The items.</param>
    /// <returns>The entries of a package of challenges.</returns>
    public static List<ProofChallengeEntryData> Challenges(IEnumerable<ProofItemData> items)
    {
        return [.. items.Select(item => (Item: item, Key: KeyOf(item))).Where(entry => entry.Key.Length > 0).DistinctBy(entry => entry.Key)
            .Select((entry, index) => new ProofChallengeEntryData { Index = index, Key = entry.Key, Challenge = entry.Item.Challenge, Open = [.. entry.Item.Open] })];
    }

    /// <summary>The confirmations of the accepted items: each export against its challenge's.</summary>
    /// <param name="items">The items.</param>
    /// <param name="rows">Their rows.</param>
    /// <param name="challenges">The rows of their challenges.</param>
    /// <returns>The entries of a package of confirmations.</returns>
    public static List<ProofConfirmEntryData> Confirmations(IReadOnlyCollection<ProofItemData> items, IEnumerable<ProofCheckRowData> rows, IReadOnlyCollection<ProofChallengeRowData> challenges)
    {
        var byIndex = items.ToDictionary(item => item.Index);
        return [.. rows.Where(row => row.Export != null).Select((row, index) =>
        {
            var item = byIndex[row.Row.Index];
            var challenge = challenges.Single(candidate => candidate.Key == KeyOf(item));
            return new ProofConfirmEntryData
            {
                Index = index,
                Key = ProofConfirmPolicy.STANDARD.ConfirmationKey(challenge.Key, row.Export!.Sha256),
                ChallengeKey = challenge.Key,
                ChallengeExportKey = challenge.ExportKey,
                Theorem = ProofLangSanitizer.Challenge(item.Challenge).Value!.Name,
                Solution = row.Export,
                Challenge = challenge.Export!
            };
        })];
    }

    #endregion
}
