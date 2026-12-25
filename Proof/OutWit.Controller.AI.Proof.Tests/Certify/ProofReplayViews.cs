using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The copies of one package of a <c>replay</c> written short, so that a table of them reads as the rules it tests: the
/// answers of one round, separated by blanks.
/// <list type="table">
/// <item>An answer: <c>a</c>, <c>b</c>, <c>c</c>, each with an outcome of its own; <c>A</c> that of <c>a</c> with other
/// axioms, <c>P</c> with another pre-check, <c>D</c> with other digests.</item>
/// <item>No answer: <c>t</c> timeout, <c>m</c> memory cap, <c>k</c> cancelled, <c>u</c> unsupported, <c>x1</c>, <c>x2</c>
/// crashed with that message, <c>f</c> a fault of the node.</item>
/// <item>A <c>?</c> behind an answer: the platform did not bind it to its package; <c>+</c>: more came than were asked
/// for.</item>
/// </list>
/// </summary>
internal static class ProofReplayViews
{
    #region Constants

    private const string SURPLUS = "+";

    #endregion

    #region Functions

    /// <summary>Reads the copies of a round.</summary>
    /// <param name="copies">The copies, written short.</param>
    /// <returns>The copies.</returns>
    public static List<ProofReplayView> Read(string copies)
    {
        var words = copies.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return [.. words.Where(word => word != SURPLUS).Select(word => Of(word.TrimEnd('?'), !word.EndsWith('?'), words.Contains(SURPLUS)))];
    }

    /// <summary>The word of an answer.</summary>
    /// <param name="view">The answer; null: none.</param>
    /// <returns>The word, or <c>-</c>.</returns>
    public static string WordOf(ProofReplayView? view)
    {
        return view?.Key is { } key ? new[] { "a", "b", "c", "A", "P", "D" }.Single(word => KeyOf(word) == key) : "-";
    }

    #endregion

    #region Tools

    private static ProofReplayView Of(string word, bool bound, bool surplus)
    {
        var copy = new ProofReplayCopyData { Ticket = "ticket", Bound = bound, Surplus = surplus };
        return word switch
        {
            "t" => Ended(copy, ProofResultWords.TIMEOUT),
            "m" => Ended(copy, ProofResultWords.MEMORY_CAP),
            "k" => Ended(copy, ProofResultWords.CANCELLED),
            "u" => Ended(copy, ProofResultWords.UNSUPPORTED),
            ['x', .. var message] => Ended(copy, ProofResultWords.CRASHED, message),
            "f" => new ProofReplayView(copy, null, "", "the machine has not the memory", ProofResultWords.MEMORY_INSUFFICIENT),
            _ => new ProofReplayView(copy, KeyOf(word), "", "", "")
        };
    }

    private static ProofReplayView Ended(ProofReplayCopyData copy, string execution, string message = "")
    {
        return new ProofReplayView(copy, null, execution, message, "");
    }

    private static ProofReplayKey KeyOf(string word)
    {
        return word switch
        {
            "a" or "b" or "c" => new ProofReplayKey("outcome " + word, "counts", "digests", "propext"),
            "A" => new ProofReplayKey("outcome a", "counts", "digests", "propext Quot.sound"),
            "P" => new ProofReplayKey("outcome a", "other counts", "digests", "propext"),
            "D" => new ProofReplayKey("outcome a", "counts", "other digests", "propext"),
            _ => throw new ArgumentException($"'{word}' is no copy of a package", nameof(word))
        };
    }

    #endregion
}
