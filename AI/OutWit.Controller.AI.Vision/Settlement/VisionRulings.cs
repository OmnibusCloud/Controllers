using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The settlement of a chunk by its copies, Smt's and Proof's rules with agreement under the tolerance:
/// <list type="bullet">
/// <item>Two answers <b>agree</b> when <see cref="VisionRowComparison.CompareChunks"/> is not <c>differ</c>: equal
/// label digests, or every frame within the tolerance. An answer within the tolerance is never a lie.</item>
/// <item><b>First answers</b> are the main fan-out's, with the repair round's and the recheck round's when those
/// answered. When every two of them agree, the chunk settles: <c>one_copy</c> for a single answer; <c>agreed</c> when two of them came
/// back bound within one fan-out (two machines); otherwise <c>unbound</c> when one of them came back unbound (the
/// platform did not tell), and <c>one_copy</c> when every one is bound but no two in one fan-out (Smt's rule: Grid keeps
/// copies apart within a call, not across two).</item>
/// <item>When two of them disagree (<c>digests_differ</c>), or a fan-out gave the chunk more answers than it asked
/// for (<c>surplus</c>), the dispute round's answers are compared pairwise. If two or three of them agree with each
/// other, those form the majority; if no two agree, or the agreement is not transitive (A agrees with B and B with
/// C, but A not with C), the outcome is <c>no_majority</c>. Fewer than two answers are <c>too_few_copies</c>. A
/// majority that rests on unbound answers which may be one machine's second answers is <c>surplus_copies</c>.</item>
/// <item>The <b>chosen answer</b> is, among the answers that agree with every member of the majority (of the first
/// answers when there was no dispute), the first by the ascending SHA-256 of its archive; the settled digest is
/// its digest. A <b>lie</b> is a taken answer that does not agree with the chosen one.</item>
/// </list>
/// A dispute that stands leaves every frame of the chunk <c>disputed</c>, and nobody is counted as lying.
/// </summary>
internal static class VisionRulings
{
    #region Constants

    /// <summary>The copies of a sampled chunk, and of every chunk of the repair round.</summary>
    public const int SAMPLE_COPIES = 2;

    /// <summary>The copies of a chunk of the dispute round.</summary>
    public const int DISPUTE_COPIES = 3;

    /// <summary>The answers a settled dispute rests on, at the least.</summary>
    public const int MAJORITY = 2;

    #endregion

    #region Functions

    /// <summary>The answers a chunk's settlement starts from.</summary>
    /// <param name="chunk">The chunk's index in the plan.</param>
    /// <param name="main">The main fan-out.</param>
    /// <param name="repair">The repair round; null when there was none.</param>
    /// <param name="recheck">The recheck round; null when there was none.</param>
    /// <returns>The first answers.</returns>
    public static VisionFirstAnswers First(int chunk, VisionRound main, VisionRound? repair, VisionRound? recheck = null)
    {
        var answers = main.Of(chunk);
        var surplus = answers.Count > 0 && main.Surplus.Contains(chunk);
        var twoMachines = TwoMachines(answers);
        foreach (var round in new[] { repair, recheck })
        {
            var again = round?.Of(chunk) ?? [];
            if (round == null || again.Count == 0)
                continue;

            answers = [.. answers, .. again];
            twoMachines |= TwoMachines(again);
            surplus |= round.Surplus.Contains(chunk);
        }

        return new VisionFirstAnswers(answers, twoMachines, surplus);
    }

    /// <summary>Why a chunk goes to three more machines.</summary>
    /// <param name="first">Its first answers.</param>
    /// <param name="agreement">How its answers compare.</param>
    /// <returns><c>surplus</c>, <c>digests_differ</c>, or null when it settles without a dispute (or has no answer).</returns>
    public static string? Cause(VisionFirstAnswers first, VisionAgreement agreement)
    {
        if (first.Copies.Count == 0)
            return null;

        if (first.Surplus)
            return VisionRunWords.SURPLUS;

        return agreement.AllAgree(first.Copies) ? null : VisionRunWords.DIGESTS_DIFFER;
    }

    /// <summary>
    /// The majority of a dispute round's answers: the two or three that agree with each other. None when no two
    /// agree, and none when the agreement is not transitive.
    /// </summary>
    /// <param name="votes">The dispute round's answers.</param>
    /// <param name="agreement">How they compare.</param>
    /// <returns>The majority; null when there is none.</returns>
    public static IReadOnlyList<VisionCopy>? Majority(IReadOnlyList<VisionCopy> votes, VisionAgreement agreement)
    {
        if (votes.Count == MAJORITY)
            return agreement.Agree(votes[0], votes[1]) ? votes : null;

        if (votes.Count != DISPUTE_COPIES)
            return null;

        var pairs = new List<(VisionCopy, VisionCopy)>();
        for (var i = 0; i < votes.Count; i++)
        {
            for (var j = i + 1; j < votes.Count; j++)
            {
                if (agreement.Agree(votes[i], votes[j]))
                    pairs.Add((votes[i], votes[j]));
            }
        }

        return pairs.Count switch
        {
            3 => votes,
            1 => [pairs[0].Item1, pairs[0].Item2],
            _ => null
        };
    }

    /// <summary>Settles a chunk, and marks the lies among its answers.</summary>
    /// <param name="chunkCase">What its settlement rests on.</param>
    /// <param name="manifest">The run's manifest: a settled frame with an index it does not map is structural.</param>
    /// <returns>The chunk as the ledger has it, and the answer the dataset takes.</returns>
    public static VisionRuling Settle(VisionChunkCase chunkCase, VisionManifestData manifest)
    {
        var frames = chunkCase.Frames;
        var chunk = new VisionLedgerChunkData
        {
            Index = chunkCase.Index,
            FirstFrame = frames[0],
            LastFrame = frames[^1],
            Answers = [.. chunkCase.Answers],
            RepairReason = chunkCase.RepairReason
        };

        var agreement = new VisionAgreement();
        var first = new VisionFirstAnswers(chunkCase.First, chunkCase.TwoMachines, chunkCase.Surplus);
        if (first.Copies.Count == 0)
        {
            chunk.Frames = VisionLedgerFrames.Unsettled(frames, VisionRunWords.NO_RESULT);
            return new VisionRuling(chunk, null);
        }

        var cause = Cause(first, agreement);
        if (cause == null)
        {
            var copies = first.Copies;
            chunk.Assurance = Assurance(copies, first.TwoMachines);
            chunk.Agreement = copies.Count == 1 ? "" : Agreement(copies);
            var agreed = Choose(copies);
            Take(chunk, agreed, manifest);
            return new VisionRuling(chunk, agreed);
        }

        chunk.DisputeCause = cause;
        chunk.FramesThatDiffer = FramesThatDiffer(first.Copies);
        chunk.FramesBeyondTolerance = FramesBeyondTolerance(first.Copies);

        var votes = chunkCase.Votes ?? [];
        if (votes.Count < MAJORITY)
            return Stand(chunk, frames, VisionRunWords.TOO_FEW_COPIES);

        if (Majority(votes, agreement) is not { } majority)
            return Stand(chunk, frames, VisionRunWords.NO_MAJORITY);

        // Two machines must have given the majority. Its bound answers are as many machines; of its unbound ones,
        // as many as the other chunks of the round are short of may be one machine's second answers, and do not
        // count.
        var others = votes.Count - majority.Count;
        var bound = majority.Count(vote => vote.Bound);
        var machines = bound + Math.Max(0, majority.Count - bound - chunkCase.Borrowable);
        if (machines < MAJORITY || machines <= others)
            return Stand(chunk, frames, VisionRunWords.SURPLUS_COPIES);

        var all = first.Copies.Concat(votes).ToList();
        var chosen = Choose(all.Where(copy => majority.All(member => agreement.Agree(copy, member))).ToList());
        foreach (var copy in all)
            copy.Answer.Lie = !agreement.Agree(copy, chosen);

        chunk.Assurance = VisionRunWords.RESOLVED;
        chunk.DisputeOutcome = VisionRunWords.RESOLVED;
        chunk.Agreement = Agreement(majority);
        Take(chunk, chosen, manifest);
        return new VisionRuling(chunk, chosen);
    }

    /// <summary>The answer the dataset takes among answers that agree: the first by the ascending SHA-256 of its archive, then by its blob.</summary>
    /// <param name="copies">The answers.</param>
    /// <returns>The answer.</returns>
    public static VisionCopy Choose(IReadOnlyList<VisionCopy> copies)
    {
        return copies
            .OrderBy(copy => copy.ImagesSha256, StringComparer.Ordinal)
            .ThenBy(copy => copy.ImagesBlobId.ToString("N"), StringComparer.Ordinal)
            .First();
    }

    #endregion

    #region Tools

    private static bool TwoMachines(IReadOnlyList<VisionCopy> copies)
    {
        return copies.Count(copy => copy.Bound) >= SAMPLE_COPIES;
    }

    /// <summary>
    /// The assurance of first answers that agree: a single answer is one copy; two bound answers of one fan-out are two
    /// machines; otherwise copies the platform did not tell of are unbound, and bound copies of different fan-outs, which
    /// may be one machine's, are one copy.
    /// </summary>
    /// <param name="copies">The first answers; at least one.</param>
    /// <param name="twoMachines">Whether two of them came back bound within one fan-out.</param>
    /// <returns>One of <see cref="VisionRunWords.ASSURANCES"/> but <c>resolved</c>.</returns>
    public static string Assurance(IReadOnlyList<VisionCopy> copies, bool twoMachines)
    {
        if (copies.Count == 1)
            return VisionRunWords.ONE_COPY;

        if (twoMachines)
            return VisionRunWords.AGREED;

        return copies.Any(copy => !copy.Bound) ? VisionRunWords.UNBOUND : VisionRunWords.ONE_COPY;
    }

    /// <summary>How answers that agree agreed: <c>digest</c> when their digests are equal, <c>tolerance</c> otherwise.</summary>
    private static string Agreement(IReadOnlyList<VisionCopy> copies)
    {
        return copies.All(copy => string.Equals(copy.LabelDigest, copies[0].LabelDigest, StringComparison.Ordinal))
            ? VisionRowComparison.DIGEST
            : VisionRowComparison.TOLERANCE;
    }

    /// <summary>The frames whose digests differ between two of the first answers, ascending.</summary>
    private static List<int> FramesThatDiffer(IReadOnlyList<VisionCopy> copies)
    {
        var frames = new SortedSet<int>();
        for (var i = 0; i < copies.Count; i++)
        {
            for (var j = i + 1; j < copies.Count; j++)
            {
                if (!string.Equals(copies[i].LabelDigest, copies[j].LabelDigest, StringComparison.Ordinal))
                    frames.UnionWith(VisionRowComparison.FramesThatDiffer(copies[i].Rows, copies[j].Rows));
            }
        }

        return [.. frames];
    }

    /// <summary>The frames whose rows disagree beyond the tolerance rule between two of the first answers, ascending.</summary>
    private static List<int> FramesBeyondTolerance(IReadOnlyList<VisionCopy> copies)
    {
        var frames = new SortedSet<int>();
        for (var i = 0; i < copies.Count; i++)
        {
            for (var j = i + 1; j < copies.Count; j++)
            {
                if (!string.Equals(copies[i].LabelDigest, copies[j].LabelDigest, StringComparison.Ordinal))
                    frames.UnionWith(VisionRowComparison.FramesBeyondTolerance(copies[i].Rows, copies[j].Rows));
            }
        }

        return [.. frames];
    }

    private static void Take(VisionLedgerChunkData chunk, VisionCopy chosen, VisionManifestData manifest)
    {
        chunk.LabelDigest = chosen.LabelDigest;
        chunk.ImagesBlobId = chosen.ImagesBlobId;
        chunk.ImagesSha256 = chosen.ImagesSha256;
        chunk.ImagesBytes = chosen.ImagesBytes;
        chunk.AnnotationsBlobId = chosen.AnnotationsBlobId;
        chunk.AnnotationsSha256 = chosen.AnnotationsSha256;
        chunk.Frames = VisionLedgerFrames.Settled(chosen.Rows, manifest);
    }

    private static VisionRuling Stand(VisionLedgerChunkData chunk, IReadOnlyList<int> frames, string outcome)
    {
        chunk.DisputeOutcome = outcome;
        chunk.Frames = VisionLedgerFrames.Unsettled(frames, VisionRunWords.DISPUTED);
        return new VisionRuling(chunk, null);
    }

    #endregion
}
