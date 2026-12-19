using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// How one package of a <c>replay</c> settles, by Smt's rules: two equal answers of its first round settle it (two
/// machines when the platform bound both); a package short of answers goes out once more to three machines, and so does
/// one whose answers differ or that had more answers than asked (one fan-out for the repair and the dispute rounds, as a
/// <c>check</c> run has); there the answer at least two of the three give, leading by two machines with no tie,
/// settles it, or the dispute stands. A copy that did not complete is no answer: never a lie, never a rejection. Two
/// copies of the first round whose programs ended alike (the same execution, the same normalised message) are the
/// package's fault, not the machines': no round sends it again, it would end so again. A lie is a completed copy
/// against the settled answer, counted when two machines or a dispute settled it.
/// </summary>
internal sealed class ProofReplayRuling
{
    #region Constants

    /// <summary>The answers that settle a package: two.</summary>
    public const int MAJORITY = 2;

    /// <summary>The endings that, alike in two copies, are the package's fault.</summary>
    public static readonly IReadOnlyList<string> ALIKE = [ProofResultWords.CRASHED, ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.UNSUPPORTED];

    /// <summary>Which ending a package without an answer states when its copies ended in several ways: the order of the stops.</summary>
    private static readonly IReadOnlyList<string> PRECEDENCE =
        [ProofResultWords.CANCELLED, ProofResultWords.MEMORY_CAP, ProofResultWords.TIMEOUT, ProofResultWords.CRASHED, ProofResultWords.UNSUPPORTED];

    #endregion

    #region Constructors

    private ProofReplayRuling()
    {
    }

    #endregion

    #region Functions

    /// <summary>
    /// What a package's first round says: whether it settles there, ends there, or goes out once more and why.
    /// </summary>
    /// <param name="first">The copies of the first round.</param>
    /// <param name="asked">The copies the first round asked for.</param>
    /// <returns>The ruling, settled or not.</returns>
    public static ProofReplayRuling First(IReadOnlyList<ProofReplayView> first, int asked)
    {
        ArgumentNullException.ThrowIfNull(first);

        var ruling = new ProofReplayRuling { CopiesAsked = asked, FirstCopies = first };
        var answers = first.Where(view => view.IsAnswer).ToList();
        ruling.CopiesCompleted = answers.Count;

        if (answers.Count > 0 && first.Any(view => view.Surplus))
            return ruling.SendAgain(ProofRunWords.SURPLUS);

        if (answers.Count >= MAJORITY && answers.Find(answer => answer.Key != answers[0].Key) is { } other)
            return ruling.SendAgain(ProofReplayKey.Cause(answers[0].Key!.Value, other.Key!.Value)!);

        if (answers.Count >= MAJORITY)
            return ruling.Settle(answers[0], ProofRunWords.COPIES, Bound(answers), []);

        if (answers.Count == 0 && Alike(first) is { } alike)
        {
            ruling.CrashedAlike = true;
            ruling.Execution = alike;
            return ruling;
        }

        return ruling.SendAgain(ProofRunWords.COPIES_SHORT);
    }

    /// <summary>
    /// What a package comes to once both its rounds are in.
    /// </summary>
    /// <param name="first">The copies of the first round.</param>
    /// <param name="asked">The copies the first round asked for.</param>
    /// <param name="again">The copies of the round that sent it again; null when it was not sent again.</param>
    /// <param name="againAsked">The copies that round asked for.</param>
    /// <returns>The ruling.</returns>
    public static ProofReplayRuling Of(IReadOnlyList<ProofReplayView> first, int asked, IReadOnlyList<ProofReplayView>? again, int againAsked)
    {
        var ruling = First(first, asked);
        if (ruling.Cause is null)
            return ruling;

        // A package that was not sent again has the answers of its first round alone.
        again ??= [];
        ruling.AgainCopies = again;
        ruling.CopiesAsked += again.Count == 0 ? 0 : againAsked;
        var answers = first.Where(view => view.IsAnswer).ToList();
        var votes = again.Where(view => view.IsAnswer).ToList();
        ruling.CopiesCompleted = answers.Count + votes.Count;
        if (answers.Count + votes.Count == 0)
            return ruling.Unanswered(first, again);

        // The answer at least two machines of the round give, leading the next by more than a tie.
        var groups = votes.GroupBy(vote => vote.Key!.Value).Select(group => group.ToList()).OrderByDescending(group => group.Count)
            .ThenBy(group => group[0].Key!.Value, Comparer<ProofReplayKey>.Create(ProofReplayKey.Order)).ToList();
        var most = groups.Count > 0 ? groups[0].Count : 0;
        var next = groups.Count > 1 ? groups[1].Count : 0;
        var surplus = again.Any(view => view.Surplus);
        var machines = groups.Count == 0 ? 0 : Bound(groups[0]) + (surplus ? 0 : groups[0].Count(vote => !vote.Bound));
        var all = answers.Concat(votes).ToList();
        var settledBy = ruling.Cause == ProofRunWords.COPIES_SHORT ? ProofRunWords.COPIES : ProofRunWords.DISPUTE;

        if (most >= MAJORITY && most > next && machines >= MAJORITY)
        {
            var leader = groups[0][0];
            ruling.Dispute = settledBy == ProofRunWords.DISPUTE ? ProofRunWords.RESOLVED : "";
            return ruling.Settle(leader, settledBy, Bound(groups[0]), [.. all.Where(answer => answer.Key != leader.Key)]);
        }

        // A short package whose few answers all agree stands on them: on no two machines of one fan-out.
        if (ruling.Cause == ProofRunWords.COPIES_SHORT && all.All(answer => answer.Key == all[0].Key))
            return ruling.Settle(all[0], ProofRunWords.ONE_COPY, Math.Min(1, Bound(all)), []);

        ruling.Dispute = votes.Count < MAJORITY ? ProofRunWords.TOO_FEW_COPIES
            : most < MAJORITY || most <= next ? ProofRunWords.NO_MAJORITY
            : ProofRunWords.SURPLUS_COPIES;

        ruling.SettledBy = ProofRunWords.DISPUTE;
        return ruling;
    }

    #endregion

    #region Tools

    private ProofReplayRuling SendAgain(string cause)
    {
        Cause = cause;
        return this;
    }

    private ProofReplayRuling Settle(ProofReplayView answer, string settledBy, int machines, List<ProofReplayView> liars)
    {
        Settled = answer;
        SettledBy = settledBy;
        MachinesAgreed = machines;
        Liars = settledBy == ProofRunWords.ONE_COPY ? [] : liars;
        Execution = ProofResultWords.COMPLETED;
        return this;
    }

    /// <summary>No copy completed: the package states how its copies ended, alike or the first of the stops, or that none ran.</summary>
    private ProofReplayRuling Unanswered(IReadOnlyList<ProofReplayView> first, IReadOnlyList<ProofReplayView>? again)
    {
        var latest = again is not null && again.Any(view => view.RanAndFailed) ? again : first;
        var failed = latest.Where(view => view.RanAndFailed).Select(view => view.Execution).ToList();
        CrashedAlike = Alike(latest) is not null;
        Execution = failed.Count == 0 ? ProofResultWords.UNAVAILABLE : PRECEDENCE.FirstOrDefault(failed.Contains) ?? ProofResultWords.CRASHED;
        return this;
    }

    /// <summary>The ending two copies or more of a round share, when every copy of it that ran ended so and none completed; null otherwise.</summary>
    private static string? Alike(IReadOnlyList<ProofReplayView> round)
    {
        var failed = round.Where(view => view.RanAndFailed).ToList();
        if (failed.Count < MAJORITY || round.Any(view => view.IsAnswer))
            return null;

        var first = failed[0];
        return ALIKE.Contains(first.Execution, StringComparer.Ordinal) && failed.All(view => view.Execution == first.Execution && view.Message == first.Message) ? first.Execution : null;
    }

    private static int Bound(IEnumerable<ProofReplayView> answers)
    {
        return answers.Count(answer => answer.Bound);
    }

    #endregion

    #region Properties

    /// <summary>Why the package goes out once more (<c>copies_short</c>, or a dispute's cause); null when it settles or ends in its first round.</summary>
    public string? Cause { get; private set; }

    /// <summary>The answer that stands; null when none does.</summary>
    public ProofReplayView? Settled { get; private set; }

    /// <summary><c>one_copy</c>, <c>copies</c> or <c>dispute</c>; empty when nothing settled.</summary>
    public string SettledBy { get; private set; } = "";

    /// <summary>The outcome of the dispute round: <c>resolved</c>, or the dispute that stands; empty without one.</summary>
    public string Dispute { get; private set; } = "";

    /// <summary>The bound copies of one fan-out that gave the settled answer.</summary>
    public int MachinesAgreed { get; private set; }

    /// <summary>The completed copies against the settled answer.</summary>
    public int Lies => Liars.Count;

    /// <summary>The completed copies against the settled answer, each the ledger's own copy.</summary>
    public IReadOnlyList<ProofReplayView> Liars { get; private set; } = [];

    /// <summary>The copies asked for, both rounds.</summary>
    public int CopiesAsked { get; private set; }

    /// <summary>The copies that completed, both rounds.</summary>
    public int CopiesCompleted { get; private set; }

    /// <summary><c>completed</c> for a settled answer or a dispute; otherwise how the copies ended, or <c>unavailable</c> when none ran.</summary>
    public string Execution { get; private set; } = ProofResultWords.COMPLETED;

    /// <summary>Whether two copies ended alike, the package's fault: it is not sent again.</summary>
    public bool CrashedAlike { get; private set; }

    /// <summary>The copies of the first round.</summary>
    public IReadOnlyList<ProofReplayView> FirstCopies { get; private set; } = [];

    /// <summary>The copies of the round that sent it again; null when it was not.</summary>
    public IReadOnlyList<ProofReplayView>? AgainCopies { get; private set; }

    /// <summary>Whether a dispute stands: no answer settled where answers differed.</summary>
    public bool Standing => ProofRunWords.DISPUTES_STANDING.Contains(Dispute, StringComparer.Ordinal);

    #endregion
}
