using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// The documents of a run, each made from the settled run's ledger alone: nothing here decides
/// anything the settlement did not, and nothing reads a node's row again. A frame is in the dataset when
/// its status is <c>ok</c>; a chunk with such a frame is a shard, named by its index. Counts by word
/// name every word of their list. <see cref="VisionDocumentWriter"/> writes them.
/// </summary>
public static class VisionDocuments
{
    #region Constants

    /// <summary>The statuses of the frames a dataset leaves out, in the order its <c>excluded</c> lists them.</summary>
    public static readonly IReadOnlyList<string> EXCLUDED = [VisionRunWords.STRUCTURAL, VisionRunWords.DISPUTED, VisionRunWords.NO_RESULT];

    /// <summary>The share of a frame's pixels above which a class dominates it: 90 %.</summary>
    public const double DOMINANT_SHARE = 0.9;

    /// <summary>The decimals a share is written with.</summary>
    public const int SHARE_DECIMALS = 6;

    #endregion

    #region Functions

    /// <summary>
    /// The chunks that are shards: those with a frame in the dataset, in frame order.
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The chunks.</returns>
    public static IReadOnlyList<VisionLedgerChunkData> Shards(VisionLedgerData ledger)
    {
        return [.. ledger.Chunks.Where(chunk => chunk.Frames.Any(frame => frame.Status == VisionRunWords.OK))];
    }

    /// <summary>
    /// The dataset's index (<c>vision-dataset/1</c>).
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <param name="annotationsSha256">The SHA-256 of each shard's COCO file, by its chunk's index.</param>
    /// <returns>The document.</returns>
    /// <exception cref="VisionDocumentException">A shard has no COCO file's digest.</exception>
    public static VisionDatasetData Dataset(VisionLedgerData ledger, IReadOnlyDictionary<int, string> annotationsSha256)
    {
        var frames = Frames(ledger).ToList();
        var shards = new List<VisionShardData>();
        foreach (var chunk in Shards(ledger))
        {
            if (!annotationsSha256.TryGetValue(chunk.Index, out var digest))
                throw new VisionDocumentException($"shard {chunk.Index} has no COCO file");

            var name = VisionDocumentWords.ShardName(chunk.Index);
            shards.Add(new VisionShardData
            {
                Name = name,
                FirstFrame = chunk.FirstFrame,
                LastFrame = chunk.LastFrame,
                Images = chunk.Frames.Count(frame => frame.Status == VisionRunWords.OK),
                ImagesFile = VisionDocumentWords.ImagesFile(name),
                ImagesSha256 = chunk.ImagesSha256,
                ImagesBytes = chunk.ImagesBytes,
                AnnotationsFile = VisionDocumentWords.AnnotationsFile(name),
                AnnotationsSha256 = digest
            });
        }

        var ok = frames.Where(item => item.Frame.Status == VisionRunWords.OK).ToList();
        return new VisionDatasetData
        {
            Name = ledger.Manifest.Name,
            FirstFrame = ledger.Options.FirstFrame,
            LastFrame = ledger.Options.LastFrame,
            Images = ok.Count,
            Annotations = ok.Sum(item => (long)item.Frame.Objects.Count),
            Categories = ledger.Manifest.Categories.Count,
            Shards = shards,
            Excluded = VisionCountData.By(EXCLUDED, frames.Select(item => item.Frame.Status).Where(status => status != VisionRunWords.OK)),
            Assurance = VisionCountData.By(VisionRunWords.ASSURANCES, ok.Select(item => item.Chunk.Assurance))
        };
    }

    /// <summary>
    /// The lines of <c>samples.jsonl</c> (<c>vision-samples/1</c>): every frame of the ledger, in frame order.
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The lines, made as they are read.</returns>
    public static IEnumerable<VisionSampleData> Samples(VisionLedgerData ledger)
    {
        foreach (var (chunk, frame) in Frames(ledger))
        {
            var ok = frame.Status == VisionRunWords.OK;
            var settled = chunk.Assurance.Length > 0;
            yield return new VisionSampleData
            {
                Frame = frame.Frame,
                Status = frame.Status,
                Structural = frame.Status == VisionRunWords.STRUCTURAL ? frame.Structural : null,
                Shard = ok ? VisionDocumentWords.ShardName(chunk.Index) : null,
                Objects = ok ? frame.Objects.Count : null,
                Assurance = settled ? chunk.Assurance : null,
                LabelDigest = settled && frame.LabelDigest.Length > 0 ? frame.LabelDigest : null
            };
        }
    }

    /// <summary>
    /// The report (<c>vision-report/1</c>).
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The document.</returns>
    public static VisionReportData Report(VisionLedgerData ledger)
    {
        var frames = Frames(ledger).ToList();
        var ok = frames.Where(item => item.Frame.Status == VisionRunWords.OK).ToList();
        var categories = Categories(ledger, ok.Select(item => item.Frame).ToList());
        var shardBytes = Shards(ledger).Select(chunk => chunk.ImagesBytes).Order().ToList();
        var structural = frames.Count(item => item.Frame.Status == VisionRunWords.STRUCTURAL);
        var blenders = Distinct(ledger, answer => answer.BlenderVersion);

        var alarms = new HashSet<string>(StringComparer.Ordinal);
        if (ledger.Chunks.Any(chunk => chunk.Answers.Any(answer => answer.Lie)))
            alarms.Add(VisionRunWords.ALARM_LIES);
        if (frames.Any(item => item.Frame.Status == VisionRunWords.DISPUTED))
            alarms.Add(VisionRunWords.ALARM_DISPUTED);
        if (ledger.Options.SamplingRate > 0 && ledger.Binding != VisionRunWords.BOUND)
            alarms.Add(VisionRunWords.ALARM_NOT_BOUND);
        if (ledger.Options.SamplingRate > 0 && ledger.Sampling != VisionRunWords.AS_ASKED)
            alarms.Add(VisionRunWords.ALARM_SAMPLING_SHORT);
        if (frames.Count > 0 && structural > frames.Count * VisionRunWords.STRUCTURAL_ALARM_SHARE)
            alarms.Add(VisionRunWords.ALARM_STRUCTURAL);
        if (categories.Any(category => category.Frames == 0))
            alarms.Add(VisionRunWords.ALARM_CATEGORY_ABSENT);
        if (categories.Any(category => category.Frames > 0 && category.Frames < ok.Count * VisionRunWords.RARE_CATEGORY_SHARE))
            alarms.Add(VisionRunWords.ALARM_CATEGORY_RARE);
        if (blenders.Count > 1)
            alarms.Add(VisionRunWords.ALARM_BLENDER_VERSIONS);
        if (frames.Count != VisionOptionsRules.Frames(ledger.Options))
            alarms.Add(VisionRunWords.ALARM_COUNT_MISMATCH);

        return new VisionReportData
        {
            Name = ledger.Manifest.Name,
            Frames = frames.Count,
            ByStatus = VisionCountData.By(VisionRunWords.STATUSES, frames.Select(item => item.Frame.Status)),
            ByAssurance = VisionCountData.By(VisionRunWords.ASSURANCES, ok.Select(item => item.Chunk.Assurance)),
            WithoutObjects = ok.Count(item => item.Frame.Objects.Count == 0),
            Categories = categories,
            StructuralByWord = VisionCountData.By(VisionRunWords.STRUCTURAL_WORDS,
                frames.Where(item => item.Frame.Status == VisionRunWords.STRUCTURAL).Select(item => item.Frame.Structural)),
            Shards = shardBytes.Count,
            ShardBytesMin = shardBytes.Count > 0 ? shardBytes[0] : null,
            ShardBytesMedian = shardBytes.Count > 0 ? NearestRank(shardBytes, 0.5) : null,
            ShardBytesMax = shardBytes.Count > 0 ? shardBytes[^1] : null,
            Options = ResolvedOptions(ledger),
            SamplingRate = ledger.Options.SamplingRate,
            Sampling = ledger.Sampling,
            Alarms = [.. VisionRunWords.ALARMS.Where(alarms.Contains)]
        };
    }

    /// <summary>
    /// The integrity document (<c>vision-integrity/2</c>).
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The document.</returns>
    public static VisionIntegrityData Integrity(VisionLedgerData ledger)
    {
        var chunks = ledger.Chunks;
        var first = chunks.ToDictionary(chunk => chunk.Index, chunk => chunk.Answers.Count(answer => answer.Taken && answer.Round != VisionRunWords.DISPUTE));
        var compared = chunks.Where(chunk => first[chunk.Index] >= 2).ToList();
        var disagreements = compared.Count(chunk => chunk.DisputeCause == VisionRunWords.DIGESTS_DIFFER);
        var disputes = chunks.Where(chunk => chunk.DisputeCause.Length > 0).ToList();

        return new VisionIntegrityData
        {
            Chunks = chunks.Count,
            CopiesMade = chunks.Sum(chunk => chunk.Answers.Count(answer => answer.Taken)),
            Compared = compared.Count,
            Agreements = compared.Count - disagreements,
            AgreementsWithinTolerance = compared.Count(chunk => chunk.DisputeCause != VisionRunWords.DIGESTS_DIFFER && chunk.Agreement == VisionRowComparison.TOLERANCE),
            Disagreements = disagreements,
            OneCopy = chunks.Count(chunk => chunk.Assurance == VisionRunWords.ONE_COPY),
            DisputeCauses = VisionCountData.By(VisionRunWords.DISPUTE_CAUSES, disputes.Select(chunk => chunk.DisputeCause)),
            DisputeOutcomes = VisionCountData.By(VisionRunWords.DISPUTE_OUTCOMES, disputes.Select(chunk => chunk.DisputeOutcome)),
            Lies = chunks.Sum(chunk => chunk.Answers.Count(answer => answer.Lie)),
            ChunksWithLies = chunks.Count(chunk => chunk.Answers.Any(answer => answer.Lie)),
            StructuralByWord = VisionCountData.By(VisionRunWords.STRUCTURAL_WORDS,
                Frames(ledger).Where(item => item.Frame.Status == VisionRunWords.STRUCTURAL).Select(item => item.Frame.Structural)),
            RepairsByReason = VisionCountData.By(VisionRunWords.REPAIR_REASONS, chunks.Where(chunk => chunk.RepairReason.Length > 0).Select(chunk => chunk.RepairReason)),
            NoResult = chunks.Count(chunk => !chunk.Answers.Any(answer => answer.Taken)),
            Rejected = Complete(VisionRunWords.REJECTED, ledger.Rejected),
            NodeFaults = Complete(RenderAnnotatedFault.All, ledger.NodeFaults),
            SamplingRate = ledger.Options.SamplingRate,
            Sampling = ledger.Sampling,
            Binding = ledger.Binding,
            ResultsBound = ledger.ResultsBound,
            ResultsUnbound = ledger.ResultsUnbound,
            FanOuts = [.. ledger.FanOuts.Select(item => item.Clone())],
            Disputes = [.. disputes.Select(chunk => Dispute(chunk, first[chunk.Index]))]
        };
    }

    /// <summary>
    /// The provenance (<c>vision-provenance/2</c>).
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The document.</returns>
    public static VisionProvenanceData Provenance(VisionLedgerData ledger)
    {
        return new VisionProvenanceData
        {
            Versions = ledger.Versions.Clone(),
            BlenderVersions = Distinct(ledger, answer => answer.BlenderVersion),
            Readers = Distinct(ledger, answer => answer.ReaderVersion),
            TemplateSha256 = ledger.TemplateSha256,
            ManifestSha256 = ledger.ManifestSha256,
            FirstFrame = ledger.Options.FirstFrame,
            LastFrame = ledger.Options.LastFrame,
            Options = ResolvedOptions(ledger),
            RenderOptions = ResolvedRenderOptions(ledger),
            Schemas = [.. VisionDocumentWords.SCHEMAS]
        };
    }

    /// <summary>
    /// The options as the run used them, with what the options left to the scene (0) resolved: the resolution its
    /// frames were rendered at, the frames' width and height as the settled rows have them (Blender's floor of the
    /// scene's resolution times its percentage; a run that settled no row keeps 0); and the samples the template's
    /// inventory says the scene sets (<see cref="VisionLedgerData.SceneSamples"/>; a run that did not read it keeps 0).
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The options.</returns>
    public static VisionOptionsData ResolvedOptions(VisionLedgerData ledger)
    {
        var options = ledger.Options.Clone();
        if (ledger.Width > 0 && ledger.Height > 0 && (options.ResolutionX == 0 || options.ResolutionY == 0))
            (options.ResolutionX, options.ResolutionY) = (ledger.Width, ledger.Height);
        if (options.Samples == 0 && ledger.SceneSamples > 0)
            options.Samples = ledger.SceneSamples;

        return options;
    }

    /// <summary>
    /// The Render options the run sent with every chunk, with the resolution and the samples they left to the scene
    /// (0) resolved as <see cref="ResolvedOptions"/> resolves them.
    /// </summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The Render options.</returns>
    public static RenderOptionsData ResolvedRenderOptions(VisionLedgerData ledger)
    {
        var options = (RenderOptionsData)ledger.RenderOptions.Clone();
        if (ledger.Width > 0 && ledger.Height > 0 && (options.ResolutionX == 0 || options.ResolutionY == 0))
            (options.ResolutionX, options.ResolutionY) = (ledger.Width, ledger.Height);
        if (options.Samples == 0 && ledger.SceneSamples > 0)
            options.Samples = ledger.SceneSamples;

        return options;
    }

    /// <summary>
    /// The value at a quantile of ascending values, by nearest rank: the value whose rank is the
    /// quantile times the count, rounded up (the first for a quantile of 0).
    /// </summary>
    /// <param name="sorted">The values, ascending; at least one.</param>
    /// <param name="quantile">The quantile, 0..1.</param>
    /// <returns>The value.</returns>
    public static long NearestRank(IReadOnlyList<long> sorted, double quantile)
    {
        var rank = (int)Math.Ceiling(quantile * sorted.Count);
        return sorted[Math.Clamp(rank, 1, sorted.Count) - 1];
    }

    #endregion

    #region Tools

    private static IEnumerable<(VisionLedgerChunkData Chunk, VisionLedgerFrameData Frame)> Frames(VisionLedgerData ledger)
    {
        return ledger.Chunks.SelectMany(chunk => chunk.Frames.Select(frame => (chunk, frame)));
    }

    private static List<VisionCategoryReportData> Categories(VisionLedgerData ledger, IReadOnlyList<VisionLedgerFrameData> ok)
    {
        var area = (long)ledger.Width * ledger.Height;
        var reports = new List<VisionCategoryReportData>();
        foreach (var category in ledger.Manifest.Categories)
        {
            var passes = ledger.Manifest.Instances.Where(instance => instance.CategoryId == category.Id).Select(instance => instance.PassIndex).ToHashSet();
            var areas = new List<long>();
            long frames = 0, dominant = 0;
            foreach (var frame in ok)
            {
                var pixels = frame.Objects.Where(item => passes.Contains(item.PassIndex)).Select(item => item.Pixels).ToList();
                if (pixels.Count == 0)
                    continue;

                frames++;
                areas.AddRange(pixels);
                if (area > 0 && pixels.Sum() > area * DOMINANT_SHARE)
                    dominant++;
            }

            areas.Sort();
            reports.Add(new VisionCategoryReportData
            {
                Id = category.Id,
                Name = category.Name,
                Instances = areas.Count,
                Frames = frames,
                Pixels = areas.Sum(),
                AreaMedian = areas.Count > 0 ? NearestRank(areas, 0.5) : null,
                AreaP5 = areas.Count > 0 ? NearestRank(areas, 0.05) : null,
                AreaP95 = areas.Count > 0 ? NearestRank(areas, 0.95) : null,
                FramesDominant = dominant,
                FramesWithout = ok.Count - frames,
                ShareWithout = ok.Count > 0 ? Math.Round((double)(ok.Count - frames) / ok.Count, SHARE_DECIMALS, MidpointRounding.ToEven) : 0
            });
        }

        return reports;
    }

    private static VisionDisputeData Dispute(VisionLedgerChunkData chunk, int firstCopies)
    {
        var round = chunk.Answers.Where(answer => answer.Taken && answer.Round == VisionRunWords.DISPUTE).ToList();
        var agreeing = chunk.DisputeOutcome == VisionRunWords.RESOLVED
            ? round.Count(answer => !answer.Lie)
            : round.GroupBy(answer => answer.LabelDigest, StringComparer.Ordinal).Select(group => group.Count()).DefaultIfEmpty(0).Max();

        return new VisionDisputeData
        {
            Chunk = chunk.Index,
            FirstFrame = chunk.FirstFrame,
            LastFrame = chunk.LastFrame,
            Cause = chunk.DisputeCause,
            FramesThatDiffer = [.. chunk.FramesThatDiffer],
            FramesBeyondTolerance = [.. chunk.FramesBeyondTolerance ?? []],
            FirstCopies = firstCopies,
            Copies = round.Count,
            Agreeing = agreeing,
            Outcome = chunk.DisputeOutcome
        };
    }

    /// <summary>
    /// A count by word that names every word of its list, in the list's order.
    /// </summary>
    private static List<VisionCountData> Complete(IReadOnlyList<string> words, IReadOnlyList<VisionCountData> counts)
    {
        foreach (var count in counts)
        {
            if (!words.Contains(count.Name))
                throw new VisionDocumentException($"'{count.Name}' is not a word of its list");
        }

        return [.. words.Select(word => VisionCountData.Of(word, counts.Where(count => count.Name == word).Sum(count => count.Count)))];
    }

    private static List<string> Distinct(VisionLedgerData ledger, Func<VisionLedgerAnswerData, string> value)
    {
        return [.. ledger.Chunks.SelectMany(chunk => chunk.Answers).Where(answer => answer.Taken).Select(value).Where(text => text.Length > 0)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    #endregion
}
