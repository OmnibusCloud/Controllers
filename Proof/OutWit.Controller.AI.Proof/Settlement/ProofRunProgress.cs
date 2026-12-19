using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the person who started a run reads between its fan-outs: which of them is next and how much it sends, and
/// how many of the items have an answer. Numbers and fixed words: nothing of an item and nothing of a machine.
/// </summary>
internal static class ProofRunProgress
{
    #region Functions

    /// <summary>What a fan-out sends.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="entries">What its packages hold together.</param>
    /// <param name="packages">The packages.</param>
    /// <returns>The words.</returns>
    public static string Sent(ProofFanOut fanOut, int entries, int packages)
    {
        return entries == 0
            ? $"{Step(fanOut)} {fanOut.Stage}: nothing to do"
            : $"{Step(fanOut)} {fanOut.Stage}: {Number(entries, fanOut.Noun)} in {Number(packages, "package")}, to {Number(fanOut.Copies, "machine")} each";
    }

    /// <summary>That what a fan-out returned is being read.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <returns>The words.</returns>
    public static string Reading(ProofFanOut fanOut)
    {
        return $"{Step(fanOut)} {fanOut.Stage}: reading what came back";
    }

    /// <summary>What a run has once a fan-out was taken in.</summary>
    /// <param name="ledger">The ledger with it.</param>
    /// <returns>The words.</returns>
    public static string Taken(ProofLedgerData ledger)
    {
        var fanOut = ProofFanOut.ALL[ledger.Sections.Count - 1];
        var section = ledger.Sections[^1];
        if (section.Entries == 0 && fanOut != ProofFanOut.REPAIRS)
            return Sent(fanOut, 0, 0);

        // The repairs are of the items: the two are one count of answers.
        return fanOut.Place <= ProofFanOut.REPAIRS.Place
            ? $"{Step(fanOut)} {fanOut.Stage}: {ledger.Sections.Sum(taken => taken.Answered)} of {Number(ledger.Sections[0].Entries, "item")} have an answer"
            : $"{Step(fanOut)} {fanOut.Stage}: {section.Answered} of {Number(section.Entries, fanOut.Noun)} have an answer";
    }

    /// <summary>That the run is being settled.</summary>
    /// <param name="ledger">The ledger with every fan-out.</param>
    /// <returns>The words.</returns>
    public static string Settling(ProofLedgerData ledger)
    {
        return $"every machine's work is in: settling {Number(ledger.Sections[0].Entries, "item")} and writing the documents";
    }

    /// <summary>What a run came to.</summary>
    /// <param name="tally">Its rows, counted.</param>
    /// <param name="alarms">The alarms its integrity document raises.</param>
    /// <returns>The words.</returns>
    public static string Settled(ProofCheckTally tally, IReadOnlyList<string> alarms)
    {
        var accepted = tally.Verdicts.GetValueOrDefault(ProofResultWords.ACCEPTED);
        var parts = new List<string> { $"{accepted} accepted, {tally.Counted.GetValueOrDefault(ProofRunWords.VERIFIED)} of them verified" };
        Add(parts, tally.Statuses.GetValueOrDefault(ProofRunWords.OK) - accepted, "with another verdict");
        Add(parts, tally.Statuses.GetValueOrDefault(ProofRunWords.DISPUTED), "disputed");
        Add(parts, tally.Statuses.GetValueOrDefault(ProofRunWords.NO_RESULT), "without a result");
        Add(parts, tally.Refused, "refused by the set's rules");
        return $"settled {Number(tally.Rows, "row")}: {string.Join(", ", parts)}; {(alarms.Count == 0 ? "no alarm" : "alarms: " + string.Join(", ", alarms))}";
    }

    #endregion

    #region Tools

    private static void Add(List<string> parts, int count, string what)
    {
        if (count > 0)
            parts.Add($"{count} {what}");
    }

    private static string Step(ProofFanOut fanOut)
    {
        return $"step {fanOut.Place + 1} of {ProofFanOut.ALL.Count},";
    }

    private static string Number(int count, string noun)
    {
        return count == 1 ? $"1 {noun}" : $"{count} {noun}s";
    }

    #endregion
}
