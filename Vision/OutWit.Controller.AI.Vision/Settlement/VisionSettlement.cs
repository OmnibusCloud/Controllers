using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// A run's rounds taken together, as Smt's settlement takes them: which chunks go out again in the repair round
/// (<see cref="Repairs"/>), which go out again in the recheck round once the first answers caught a lie
/// (<see cref="Rechecks"/>), which go to three more machines (<see cref="Disputes"/>), and the ledger of the whole
/// run (<see cref="Settle"/>), each chunk settled by <see cref="VisionRulings"/>. The steps read the rounds the
/// same way, so they agree on every answer.
/// </summary>
internal static class VisionSettlement
{
    #region Functions

    /// <summary>Reads the main fan-out: every chunk of the plan, two copies at most, a chunk with more marked for a dispute.</summary>
    /// <param name="plan">The run's chunks.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="context">The blobs and the blob ids seen so far.</param>
    /// <param name="cancellation">Ends the reading.</param>
    /// <returns>The round.</returns>
    public static Task<VisionRound> ReadMainAsync(VisionPlan plan, IEnumerable<RenderAnnotatedBatchData?> returned, VisionIntakeContext context, CancellationToken cancellation)
    {
        return VisionIntake.ReadAsync(VisionRunWords.MAIN, plan, [.. Enumerable.Range(0, plan.Chunks.Count)], returned, VisionRulings.SAMPLE_COPIES, surplusIsSuspect: true,
            context, cancellation);
    }

    /// <summary>Reads the repair round: the chunks it sent, two copies each, a chunk with more marked for a dispute.</summary>
    /// <param name="plan">The run's chunks.</param>
    /// <param name="issued">The chunks it sent.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="context">The blobs and the blob ids seen so far.</param>
    /// <param name="cancellation">Ends the reading.</param>
    /// <returns>The round.</returns>
    public static Task<VisionRound> ReadRepairAsync(VisionPlan plan, IEnumerable<RenderTaskBatchData> issued, IEnumerable<RenderAnnotatedBatchData?> returned,
        VisionIntakeContext context, CancellationToken cancellation)
    {
        return VisionIntake.ReadAsync(VisionRunWords.REPAIR, plan, plan.IndicesOf(issued), returned, VisionRulings.SAMPLE_COPIES, surplusIsSuspect: true, context, cancellation);
    }

    /// <summary>Reads the recheck round: the chunks it sent, two copies each, a chunk with more marked for a dispute.</summary>
    /// <param name="plan">The run's chunks.</param>
    /// <param name="issued">The chunks it sent; none for a script without the round (Vision.Scripts 1.0.0).</param>
    /// <param name="returned">What came back.</param>
    /// <param name="context">The blobs and the blob ids seen so far.</param>
    /// <param name="cancellation">Ends the reading.</param>
    /// <returns>The round.</returns>
    public static Task<VisionRound> ReadRecheckAsync(VisionPlan plan, IEnumerable<RenderTaskBatchData> issued, IEnumerable<RenderAnnotatedBatchData?> returned,
        VisionIntakeContext context, CancellationToken cancellation)
    {
        return VisionIntake.ReadAsync(VisionRunWords.RECHECK, plan, plan.IndicesOf(issued), returned, VisionRulings.SAMPLE_COPIES, surplusIsSuspect: true, context, cancellation);
    }

    /// <summary>Reads the dispute round: the chunks it sent, three copies each, a chunk with more losing them all.</summary>
    /// <param name="plan">The run's chunks.</param>
    /// <param name="issued">The chunks it sent.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="context">The blobs and the blob ids seen so far.</param>
    /// <param name="cancellation">Ends the reading.</param>
    /// <returns>The round.</returns>
    public static Task<VisionRound> ReadDisputeAsync(VisionPlan plan, IEnumerable<RenderTaskBatchData> issued, IEnumerable<RenderAnnotatedBatchData?> returned,
        VisionIntakeContext context, CancellationToken cancellation)
    {
        return VisionIntake.ReadAsync(VisionRunWords.DISPUTE, plan, plan.IndicesOf(issued), returned, VisionRulings.DISPUTE_COPIES, surplusIsSuspect: false, context, cancellation);
    }

    /// <summary>The chunks the main fan-out asked for twice, as far as the host can know.</summary>
    /// <param name="main">The main fan-out.</param>
    /// <param name="rate">The sampling rate it ran under.</param>
    /// <returns>
    /// Every chunk when the rate asks for every one; otherwise those for which two results or more came back, taken
    /// or not. Grid picks the chunks at random, so a sampled chunk of which a single result came back is not known.
    /// </returns>
    public static HashSet<int> Sampled(VisionRound main, double rate)
    {
        var every = rate > 0 && main.Issued.Count > 0 && VisionOptionsRules.Copied(main.Issued.Count, rate) >= main.Issued.Count;
        return main.Issued.Where(chunk => every || main.ReturnedFor(chunk) >= VisionRulings.SAMPLE_COPIES).ToHashSet();
    }

    /// <summary>The chunks that go out once more, to two machines: those without an answer, and the sampled ones short of their two.</summary>
    /// <param name="main">The main fan-out.</param>
    /// <param name="rate">The sampling rate it ran under.</param>
    /// <returns>The chunks, by their index in the plan, in frame order.</returns>
    public static List<int> Repairs(VisionRound main, double rate)
    {
        var sampled = Sampled(main, rate);
        return [.. main.Issued.Where(chunk => main.Of(chunk).Count == 0 || (sampled.Contains(chunk) && main.Of(chunk).Count < VisionRulings.SAMPLE_COPIES)).Order()];
    }

    /// <summary>
    /// The chunks that go out once more, to two machines, in the recheck round: when the first answers of the main
    /// fan-out and the repair round send a chunk to a dispute (a lie the dispute round counts, or a surplus), every
    /// chunk whose first answers agree but would settle as <c>one_copy</c>. Its two new answers are on two machines
    /// (Grid keeps the copies of one item apart within a call), so at least one of them is not the machine of the
    /// answer it had, and no machine is named or avoided. Without such a dispute nothing goes out.
    /// </summary>
    /// <param name="main">The main fan-out.</param>
    /// <param name="repair">The repair round.</param>
    /// <returns>The chunks, by their index in the plan, in frame order; and why they go (one of <see cref="VisionRunWords.RECHECK_REASONS"/>), null when none goes.</returns>
    public static (List<int> Chunks, string? Reason) Rechecks(VisionRound main, VisionRound repair)
    {
        var causes = new HashSet<string>(StringComparer.Ordinal);
        var single = new List<int>();
        foreach (var chunk in main.Issued.Distinct().Order())
        {
            var first = VisionRulings.First(chunk, main, repair);
            try
            {
                if (VisionRulings.Cause(first, new VisionAgreement()) is { } cause)
                    causes.Add(cause);
                else if (first.Copies.Count > 0 && VisionRulings.Assurance(first.Copies, first.TwoMachines) == VisionRunWords.ONE_COPY)
                    single.Add(chunk);
            }
            finally
            {
                foreach (var copy in first.Copies)
                    copy.Release();
            }
        }

        var reason = VisionRunWords.RECHECK_REASONS.FirstOrDefault(causes.Contains);
        return reason == null || single.Count == 0 ? ([], null) : (single, reason);
    }

    /// <summary>The chunks that go to three more machines: those whose first answers disagree, or of which a fan-out returned more than it asked for.</summary>
    /// <param name="main">The main fan-out.</param>
    /// <param name="repair">The repair round.</param>
    /// <param name="recheck">The recheck round.</param>
    /// <returns>The chunks, by their index in the plan, in frame order.</returns>
    public static List<int> Disputes(VisionRound main, VisionRound repair, VisionRound recheck)
    {
        var disputes = new List<int>();
        foreach (var chunk in main.Issued.Order())
        {
            var first = VisionRulings.First(chunk, main, repair, recheck);
            try
            {
                if (VisionRulings.Cause(first, new VisionAgreement()) != null)
                    disputes.Add(chunk);
            }
            finally
            {
                foreach (var copy in first.Copies)
                    copy.Release();
            }
        }

        return disputes;
    }

    /// <summary>Settles every chunk of a run and writes its ledger.</summary>
    /// <param name="run">The run: its plan, its three rounds, its rate and what the documents say of it.</param>
    /// <returns>The ledger.</returns>
    public static VisionLedgerData Settle(VisionRunInput run)
    {
        var (plan, main, repair, recheck, dispute) = (run.Plan, run.Main, run.Repair, run.Recheck, run.Dispute);
        var sampled = Sampled(main, run.Rate);
        var borrowable = Borrowable(dispute);
        var repaired = repair.Issued.ToHashSet();
        var disputed = dispute.Issued.ToHashSet();

        var chunks = new List<VisionLedgerChunkData>(plan.Chunks.Count);
        var (width, height, sampledShort) = (0, 0, 0);
        for (var index = 0; index < plan.Chunks.Count; index++)
        {
            var first = VisionRulings.First(index, main, repair, recheck);
            var chunkCase = new VisionChunkCase
            {
                Index = index,
                Frames = plan.Frames[index],
                First = first.Copies,
                TwoMachines = first.TwoMachines,
                Surplus = first.Surplus,
                Votes = disputed.Contains(index) ? dispute.Of(index) : null,
                Borrowable = borrowable.GetValueOrDefault(index),
                Answers = [.. main.AnswersOf(index), .. repair.AnswersOf(index), .. recheck.AnswersOf(index), .. dispute.AnswersOf(index)],
                RepairReason = !repaired.Contains(index) ? "" : main.Of(index).Count == 0 ? main.Fate(index) : VisionRunWords.COPIES_SHORT
            };

            try
            {
                var ruling = VisionRulings.Settle(chunkCase, run.Manifest);
                chunks.Add(ruling.Chunk);
                if (width == 0 && ruling.Chosen is { } chosen)
                    (width, height) = (chosen.Rows[0].Width, chosen.Rows[0].Height);
            }
            finally
            {
                foreach (var copy in first.Copies.Concat(dispute.Of(index)))
                    copy.Release();
            }

            var answers = main.Of(index).Count;
            var again = repair.Of(index).Count;
            if (sampled.Contains(index) && answers + again > 0 && answers < VisionRulings.SAMPLE_COPIES && again < VisionRulings.SAMPLE_COPIES)
                sampledShort++;
        }

        var rounds = new[] { main, repair, recheck, dispute };
        var recheckReason = recheck.Issued.Count > 0 ? Rechecks(main, repair).Reason : null;
        var asked = VisionOptionsRules.Copied(main.Issued.Count, run.Rate);
        var (bound, unbound) = (rounds.Sum(round => round.BoundResults), rounds.Sum(round => round.UnboundResults));

        return new VisionLedgerData
        {
            Manifest = run.Manifest,
            Options = run.Options,
            RenderOptions = run.RenderOptions,
            Width = width,
            Height = height,
            Sampling = !(run.Rate > 0) ? VisionRunWords.NONE : sampled.Count < asked || sampledShort > 0 ? VisionRunWords.SHORT : VisionRunWords.AS_ASKED,
            Binding = (bound, unbound) switch
            {
                (0, 0) => VisionRunWords.NONE,
                (_, 0) => VisionRunWords.BOUND,
                (0, _) => VisionRunWords.UNBOUND,
                _ => VisionRunWords.MIXED
            },
            ResultsBound = bound,
            ResultsUnbound = unbound,
            Rejected = VisionCountData.By(VisionRunWords.REJECTED, rounds.SelectMany(round => round.Rejected)),
            NodeFaults = VisionCountData.By(RenderAnnotatedFault.All, rounds.SelectMany(round => round.Faults)),
            Chunks = chunks,
            FanOuts =
            [
                FanOut(main, VisionRulings.SAMPLE_COPIES, asked),
                FanOut(repair, VisionRulings.SAMPLE_COPIES, repair.Issued.Count),
                FanOut(recheck, VisionRulings.SAMPLE_COPIES, recheck.Issued.Count, recheckReason),
                FanOut(dispute, VisionRulings.DISPUTE_COPIES, dispute.Issued.Count)
            ],
            Versions = run.Versions,
            TemplateSha256 = run.TemplateSha256,
            ManifestSha256 = run.ManifestSha256,
            SceneSamples = run.Options.Samples == 0 && run.SceneSamples is > 0 and <= VisionOptionsRules.MAX_SAMPLES ? run.SceneSamples.Value : 0
        };
    }

    #endregion

    #region Tools

    /// <summary>
    /// For each chunk of the dispute round, how many of its unbound answers may be another chunk's: the answers the
    /// other chunks of the round are short of, which a machine may have given back under this chunk's name.
    /// </summary>
    private static Dictionary<int, int> Borrowable(VisionRound dispute)
    {
        var missing = dispute.Issued.Distinct().ToDictionary(chunk => chunk, chunk => Math.Max(0, VisionRulings.DISPUTE_COPIES - dispute.ReturnedFor(chunk)));
        var total = missing.Values.Sum();
        return missing.ToDictionary(pair => pair.Key, pair => total - pair.Value);
    }

    /// <summary>What a fan-out was asked for and what came back, in chunks.</summary>
    private static VisionLedgerFanOutData FanOut(VisionRound round, int copies, int selected, string? reason = null)
    {
        return new VisionLedgerFanOutData
        {
            Round = round.Name,
            Chunks = round.Issued.Count,
            Copies = copies,
            Selected = selected,
            Complete = round.Issued.Count(chunk => round.Of(chunk).Count >= copies),
            Unanswered = round.Issued.Count(chunk => round.Of(chunk).Count == 0),
            Reason = reason
        };
    }

    #endregion
}
