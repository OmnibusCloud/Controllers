using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Coco;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The fixture ledgers of the golden documents: six runs of 64 frames in two chunks of 32, each as a
/// settlement would leave it, the outcome of every chunk written in by hand (the settlement itself is not
/// here): a clean run; a dispute that three more machines resolved; a dispute with no majority; results
/// refused and a node's fault, repaired; frames that fail structural checks; and a run on a Grid that
/// does not bind its answers. The rows of each answer are the golden frames' (<see cref="VisionGoldenFrames"/>).
/// </summary>
internal static class VisionGoldenRuns
{
    #region Constants

    /// <summary>The run where every check holds.</summary>
    public const string CLEAN = "clean";

    /// <summary>The run where a liar's copy was outvoted.</summary>
    public const string DISPUTE_RESOLVED = "dispute-resolved";

    /// <summary>The run where three more copies did not agree.</summary>
    public const string DISPUTE_NO_MAJORITY = "dispute-no-majority";

    /// <summary>The run with refused results and a node's fault.</summary>
    public const string REFUSALS = "refusals";

    /// <summary>The run with structural failures.</summary>
    public const string STRUCTURAL = "structural";

    /// <summary>The run on a Grid older than 1.4.0.</summary>
    public const string UNBOUND = "unbound";

    /// <summary>The Blender version the answers name.</summary>
    public const string BLENDER = "Blender 5.1.0";

    /// <summary>The controller's version the documents name.</summary>
    public const string CONTROLLER_VERSION = "1.0.3";

    /// <summary>The day the dataset was assembled, from the server.</summary>
    public static readonly DateOnly COMPLETED = new(2026, 12, 11);

    /// <summary>Every run, in the order the README names them.</summary>
    public static readonly IReadOnlyList<string> NAMES = [CLEAN, DISPUTE_RESOLVED, DISPUTE_NO_MAJORITY, REFUSALS, STRUCTURAL, UNBOUND];

    #endregion

    #region Functions

    /// <summary>A run by its name.</summary>
    /// <param name="name">One of <see cref="NAMES"/>.</param>
    /// <returns>The run.</returns>
    public static VisionGoldenRun Of(string name)
    {
        return name switch
        {
            CLEAN => Clean(),
            DISPUTE_RESOLVED => DisputeResolved(),
            DISPUTE_NO_MAJORITY => DisputeNoMajority(),
            REFUSALS => Refusals(),
            STRUCTURAL => Structural(),
            UNBOUND => Unbound(),
            _ => throw new ArgumentException(name, nameof(name))
        };
    }

    /// <summary>
    /// Every document of a run, by its file name, as the writers write them: the dataset's index, the
    /// samples, the report, the integrity, the provenance and every shard's COCO file.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns>The documents.</returns>
    public static IReadOnlyDictionary<string, byte[]> Documents(VisionGoldenRun run)
    {
        var documents = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var digests = new Dictionary<int, string>();
        foreach (var chunk in VisionDocuments.Shards(run.Ledger))
        {
            var ok = chunk.Frames.Where(frame => frame.Status == VisionRunWords.OK).Select(frame => frame.Frame).ToHashSet();
            var coco = VisionCocoWriter.Write(run.Ledger.Manifest, [.. run.Rows[chunk.Index].Where(row => ok.Contains(row.Frame))], CONTROLLER_VERSION, COMPLETED);
            var name = VisionDocumentWords.AnnotationsFile(VisionDocumentWords.ShardName(chunk.Index));
            documents[name] = coco;
            digests[chunk.Index] = VisionLabelDigest.Hex(SHA256.HashData(coco));
        }

        documents[VisionDocumentWords.DATASET_FILE] = VisionDocumentWriter.Dataset(VisionDocuments.Dataset(run.Ledger, digests));
        documents[VisionDocumentWords.SAMPLES_FILE] = VisionDocumentWriter.Samples(VisionDocuments.Samples(run.Ledger));
        documents[VisionDocumentWords.REPORT_FILE] = VisionDocumentWriter.Report(VisionDocuments.Report(run.Ledger));
        documents[VisionDocumentWords.INTEGRITY_FILE] = VisionDocumentWriter.Integrity(VisionDocuments.Integrity(run.Ledger));
        documents[VisionDocumentWords.PROVENANCE_FILE] = VisionDocumentWriter.Provenance(VisionDocuments.Provenance(run.Ledger));
        return documents;
    }

    #endregion

    #region Runs

    private static VisionGoldenRun Clean()
    {
        var manifest = VisionGoldenFrames.Manifest();
        var first = VisionGoldenFrames.Rows(1, 32);
        var second = VisionGoldenFrames.Rows(33, 64);
        var chunks = new List<VisionLedgerChunkData>
        {
            Settled(0, first, manifest, [Taken(VisionRunWords.MAIN, first, "a"), Taken(VisionRunWords.MAIN, first, "b")], VisionRunWords.AGREED, VisionRowComparison.DIGEST),
            Settled(1, second, manifest, [Taken(VisionRunWords.MAIN, second, "a")], VisionRunWords.ONE_COPY, "")
        };

        return Run(CLEAN, manifest, chunks, first, second, [FanOut(VisionRunWords.MAIN, 2, 2, 1, 1, 0), Empty(VisionRunWords.REPAIR, 2), Empty(VisionRunWords.RECHECK, 2), Empty(VisionRunWords.DISPUTE, 3)],
            VisionRunWords.AS_ASKED, VisionRunWords.BOUND, bound: 3, unbound: 0);
    }

    private static VisionGoldenRun DisputeResolved()
    {
        var manifest = VisionGoldenFrames.Manifest();
        var first = VisionGoldenFrames.Rows(1, 32);
        var shifted = VisionGoldenFrames.Rows(1, 32, VisionGoldenFrames.SHIFTED);
        var second = VisionGoldenFrames.Rows(33, 64);
        var disputed = Settled(0, first, manifest,
        [
            Taken(VisionRunWords.MAIN, first, "a"), Taken(VisionRunWords.MAIN, shifted, "b", lie: true),
            Taken(VisionRunWords.DISPUTE, first, "c"), Taken(VisionRunWords.DISPUTE, first, "d"), Taken(VisionRunWords.DISPUTE, shifted, "e", lie: true)
        ], VisionRunWords.RESOLVED, VisionRowComparison.DIGEST);
        disputed.DisputeCause = VisionRunWords.DIGESTS_DIFFER;
        disputed.DisputeOutcome = VisionRunWords.RESOLVED;
        disputed.FramesThatDiffer = [.. VisionRowComparison.FramesThatDiffer(first, shifted)];
        disputed.FramesBeyondTolerance = [.. VisionRowComparison.FramesBeyondTolerance(first, shifted)];

        // The lie sends the chunk that rests on one answer once more, to two machines, before the dispute round.
        var rechecked = Settled(1, second, manifest,
            [Taken(VisionRunWords.MAIN, second, "a"), Taken(VisionRunWords.RECHECK, second, "b"), Taken(VisionRunWords.RECHECK, second, "c")],
            VisionRunWords.AGREED, VisionRowComparison.DIGEST);
        var chunks = new List<VisionLedgerChunkData> { disputed, rechecked };
        return Run(DISPUTE_RESOLVED, manifest, chunks, first, second,
            [
                FanOut(VisionRunWords.MAIN, 2, 2, 1, 1, 0), Empty(VisionRunWords.REPAIR, 2), FanOut(VisionRunWords.RECHECK, 1, 2, 1, 1, 0, VisionRunWords.DIGESTS_DIFFER),
                FanOut(VisionRunWords.DISPUTE, 1, 3, 1, 1, 0)
            ],
            VisionRunWords.AS_ASKED, VisionRunWords.BOUND, bound: 8, unbound: 0);
    }

    private static VisionGoldenRun DisputeNoMajority()
    {
        var manifest = VisionGoldenFrames.Manifest();
        var first = VisionGoldenFrames.Rows(1, 32);
        var shifted = VisionGoldenFrames.Rows(1, 32, VisionGoldenFrames.SHIFTED);
        var dropped = VisionGoldenFrames.Rows(1, 32, VisionGoldenFrames.DROPPED);
        var second = VisionGoldenFrames.Rows(33, 64);
        var disputed = new VisionLedgerChunkData
        {
            Index = 0,
            FirstFrame = 1,
            LastFrame = 32,
            Answers =
            [
                Taken(VisionRunWords.MAIN, first, "a"), Taken(VisionRunWords.MAIN, shifted, "b"),
                Taken(VisionRunWords.DISPUTE, first, "c"), Taken(VisionRunWords.DISPUTE, shifted, "d"), Taken(VisionRunWords.DISPUTE, dropped, "e")
            ],
            DisputeCause = VisionRunWords.DIGESTS_DIFFER,
            DisputeOutcome = VisionRunWords.NO_MAJORITY,
            FramesThatDiffer = [.. VisionRowComparison.FramesThatDiffer(first, shifted)],
            FramesBeyondTolerance = [.. VisionRowComparison.FramesBeyondTolerance(first, shifted)],
            Frames = VisionLedgerFrames.Unsettled(Enumerable.Range(1, 32), VisionRunWords.DISPUTED)
        };

        // The disagreement sends the chunk that rests on one answer once more, to two machines, whatever the dispute comes to.
        var rechecked = Settled(1, second, manifest,
            [Taken(VisionRunWords.MAIN, second, "a"), Taken(VisionRunWords.RECHECK, second, "b"), Taken(VisionRunWords.RECHECK, second, "c")],
            VisionRunWords.AGREED, VisionRowComparison.DIGEST);
        var chunks = new List<VisionLedgerChunkData> { disputed, rechecked };
        return Run(DISPUTE_NO_MAJORITY, manifest, chunks, first, second,
            [
                FanOut(VisionRunWords.MAIN, 2, 2, 1, 1, 0), Empty(VisionRunWords.REPAIR, 2), FanOut(VisionRunWords.RECHECK, 1, 2, 1, 1, 0, VisionRunWords.DIGESTS_DIFFER),
                FanOut(VisionRunWords.DISPUTE, 1, 3, 1, 1, 0)
            ],
            VisionRunWords.AS_ASKED, VisionRunWords.BOUND, bound: 8, unbound: 0);
    }

    private static VisionGoldenRun Refusals()
    {
        var manifest = VisionGoldenFrames.Manifest();
        var first = VisionGoldenFrames.Rows(1, 32);
        var second = VisionGoldenFrames.Rows(33, 64);
        var short1 = Settled(0, first, manifest,
        [
            Taken(VisionRunWords.MAIN, first, "a"), Refused(VisionRunWords.MAIN, VisionRunWords.CONTENT), Refused(VisionRunWords.MAIN, VisionRunWords.DUPLICATE),
            Taken(VisionRunWords.REPAIR, first, "b"), Taken(VisionRunWords.REPAIR, first, "c")
        ], VisionRunWords.AGREED, VisionRowComparison.DIGEST);
        short1.RepairReason = VisionRunWords.COPIES_SHORT;
        var faulted = Settled(1, second, manifest,
        [
            new VisionLedgerAnswerData { Round = VisionRunWords.MAIN, Bound = true, Fault = RenderAnnotatedFault.BLENDER_FAILED, ReaderVersion = VisionDocumentWords.READER },
            Taken(VisionRunWords.REPAIR, second, "b"), Taken(VisionRunWords.REPAIR, second, "a")
        ], VisionRunWords.AGREED, VisionRowComparison.DIGEST);
        faulted.RepairReason = VisionRunWords.NODE_FAULT;

        var run = Run(REFUSALS, manifest, [short1, faulted], first, second,
            [FanOut(VisionRunWords.MAIN, 2, 2, 1, 0, 1), FanOut(VisionRunWords.REPAIR, 2, 2, 2, 2, 0), Empty(VisionRunWords.RECHECK, 2), Empty(VisionRunWords.DISPUTE, 3)],
            VisionRunWords.AS_ASKED, VisionRunWords.BOUND, bound: 9, unbound: 0);
        run.Ledger.Rejected = VisionCountData.By(VisionRunWords.REJECTED, [VisionRunWords.UNKNOWN_TICKET, VisionRunWords.DUPLICATE, VisionRunWords.CONTENT]);
        run.Ledger.NodeFaults = VisionCountData.By(RenderAnnotatedFault.All, [RenderAnnotatedFault.BLENDER_FAILED]);
        return run;
    }

    private static VisionGoldenRun Structural()
    {
        var manifest = VisionGoldenFrames.Manifest(plate: true);
        var first = VisionGoldenFrames.Rows(1, 32);
        var second = VisionGoldenFrames.Rows(33, 64);
        Replace(first, VisionTestRows.Failed(3, VisionGoldenFrames.WIDTH, VisionGoldenFrames.HEIGHT, RenderAnnotationStatus.INDEX_NOT_INTEGRAL, VisionGoldenFrames.Labels(3)));
        Replace(first, VisionTestRows.Failed(10, VisionGoldenFrames.WIDTH, VisionGoldenFrames.HEIGHT, RenderAnnotationStatus.SIZE_MISMATCH));
        Replace(first, VisionTestRows.Failed(20, VisionGoldenFrames.WIDTH, VisionGoldenFrames.HEIGHT, RenderAnnotationStatus.IMAGE_INVALID, VisionGoldenFrames.Labels(20)));
        Replace(second, VisionTestRows.Failed(40, VisionGoldenFrames.WIDTH, VisionGoldenFrames.HEIGHT, RenderAnnotationStatus.LABELS_TOO_LARGE, VisionGoldenFrames.Labels(40)));
        var unmapped = VisionGoldenFrames.Labels(50);
        unmapped[^1] = 9;
        Replace(second, VisionTestRows.Ok(50, VisionGoldenFrames.WIDTH, VisionGoldenFrames.HEIGHT, unmapped));

        var chunks = new List<VisionLedgerChunkData>
        {
            Settled(0, first, manifest, [Taken(VisionRunWords.MAIN, first, "a"), Taken(VisionRunWords.MAIN, first, "b")], VisionRunWords.AGREED, VisionRowComparison.DIGEST),
            Settled(1, second, manifest, [Taken(VisionRunWords.MAIN, second, "a")], VisionRunWords.ONE_COPY, "")
        };

        var run = Run(STRUCTURAL, manifest, chunks, first, second,
            [FanOut(VisionRunWords.MAIN, 2, 2, 1, 1, 0), Empty(VisionRunWords.REPAIR, 2), Empty(VisionRunWords.RECHECK, 2), Empty(VisionRunWords.DISPUTE, 3)],
            VisionRunWords.AS_ASKED, VisionRunWords.BOUND, bound: 3, unbound: 0);

        // Its options leave the resolution and the samples to the scene: the documents say the resolution the frames were
        // rendered at, and the samples the template's inventory says the scene sets.
        run.Ledger.Options.ResolutionX = run.Ledger.Options.ResolutionY = run.Ledger.Options.Samples = 0;
        run.Ledger.RenderOptions.ResolutionX = run.Ledger.RenderOptions.ResolutionY = run.Ledger.RenderOptions.Samples = 0;
        run.Ledger.SceneSamples = 32;
        return run;
    }

    private static VisionGoldenRun Unbound()
    {
        var manifest = VisionGoldenFrames.Manifest();
        var first = VisionGoldenFrames.Rows(1, 32);
        var second = VisionGoldenFrames.Rows(33, 64);
        var chunks = new List<VisionLedgerChunkData>
        {
            Settled(0, first, manifest, [Taken(VisionRunWords.MAIN, first, "a", bound: false), Taken(VisionRunWords.MAIN, first, "b", bound: false)],
                VisionRunWords.UNBOUND, VisionRowComparison.DIGEST),
            Settled(1, second, manifest, [Taken(VisionRunWords.MAIN, second, "a", bound: false)], VisionRunWords.ONE_COPY, "")
        };

        var run = Run(UNBOUND, manifest, chunks, first, second, [FanOut(VisionRunWords.MAIN, 2, 2, 1, 1, 0), Empty(VisionRunWords.REPAIR, 2), Empty(VisionRunWords.RECHECK, 2), Empty(VisionRunWords.DISPUTE, 3)],
            VisionRunWords.AS_ASKED, VisionRunWords.UNBOUND, bound: 0, unbound: 3);
        run.Ledger.Versions.Grid = "1.2.0";
        return run;
    }

    #endregion

    #region Tools

    private static VisionGoldenRun Run(string name, VisionManifestData manifest, List<VisionLedgerChunkData> chunks, List<VisionAnnotationRow> first,
        List<VisionAnnotationRow> second, List<VisionLedgerFanOutData> fanOuts, string sampling, string binding, int bound, int unbound)
    {
        var ledger = new VisionLedgerData
        {
            Manifest = manifest,
            Options = new VisionOptionsData
            {
                FirstFrame = 1, LastFrame = 64, ResolutionX = VisionGoldenFrames.WIDTH, ResolutionY = VisionGoldenFrames.HEIGHT, Samples = 16, Denoise = false,
                SamplingRate = VisionOptionsRules.DEFAULT_SAMPLING_RATE, BatchSize = 32
            },
            RenderOptions = new RenderOptionsData
            {
                Engine = RenderEngine.Cycles, Format = RenderFormat.EXRMultiLayer, ColorDepth = RenderColorDepth.Sixteen, ResolutionX = VisionGoldenFrames.WIDTH,
                ResolutionY = VisionGoldenFrames.HEIGHT, Samples = 16, Denoise = false, BatchSize = 32, PassObjectIndex = true
            },
            Width = VisionGoldenFrames.WIDTH,
            Height = VisionGoldenFrames.HEIGHT,
            Sampling = sampling,
            Binding = binding,
            ResultsBound = bound,
            ResultsUnbound = unbound,
            Rejected = VisionCountData.By(VisionRunWords.REJECTED, []),
            NodeFaults = VisionCountData.By(RenderAnnotatedFault.All, []),
            Chunks = chunks,
            FanOuts = fanOuts,
            Versions = new VisionLedgerVersionsData
            {
                Vision = CONTROLLER_VERSION, VisionModel = CONTROLLER_VERSION, Render = "1.24.0", RenderModel = "1.9.0", Grid = "1.4.0", BlenderAssetRelease = "render-v1.15.3"
            },
            TemplateSha256 = VisionTestRows.Sha256("objects-on-plane.blend"),
            ManifestSha256 = VisionLabelDigest.Hex(SHA256.HashData(VisionManifestWriter.Write(manifest)))
        };

        return new VisionGoldenRun(name, ledger, new Dictionary<int, List<VisionAnnotationRow>> { [0] = first, [1] = second });
    }

    /// <summary>
    /// A settled chunk: the answer the dataset takes is the first, by its archive's SHA-256, of those
    /// whose labels are the settled ones.
    /// </summary>
    private static VisionLedgerChunkData Settled(int index, List<VisionAnnotationRow> rows, VisionManifestData manifest, List<VisionLedgerAnswerData> answers,
        string assurance, string agreement)
    {
        var chosen = answers.Where(answer => answer.Taken && !answer.Lie).OrderBy(answer => answer.ImagesSha256, StringComparer.Ordinal).First();
        return new VisionLedgerChunkData
        {
            Index = index,
            FirstFrame = rows[0].Frame,
            LastFrame = rows[^1].Frame,
            Answers = answers,
            Assurance = assurance,
            Agreement = agreement,
            LabelDigest = Digest(rows),
            ImagesBlobId = Id($"images-{index}"),
            ImagesSha256 = chosen.ImagesSha256,
            ImagesBytes = 40_000 + 1_000 * index + rows.Count(row => row.Status == RenderAnnotationStatus.OK),
            AnnotationsBlobId = Id($"annotations-{index}"),
            AnnotationsSha256 = VisionLabelDigest.Hex(SHA256.HashData(VisionTestRows.Blob(rows))),
            Frames = VisionLedgerFrames.Settled(rows, manifest)
        };
    }

    private static VisionLedgerAnswerData Taken(string round, List<VisionAnnotationRow> rows, string copy, bool bound = true, bool lie = false)
    {
        return new VisionLedgerAnswerData
        {
            Round = round,
            Bound = bound,
            LabelDigest = Digest(rows),
            ImagesSha256 = VisionTestRows.Sha256($"images-{rows[0].Frame}-{copy}"),
            BlenderVersion = BLENDER,
            ReaderVersion = VisionDocumentWords.READER,
            Lie = lie
        };
    }

    private static VisionLedgerAnswerData Refused(string round, string reason)
    {
        return new VisionLedgerAnswerData { Round = round, Bound = true, Refusal = reason };
    }

    private static VisionLedgerFanOutData FanOut(string round, int chunks, int copies, int selected, int complete, int unanswered, string? reason = null)
    {
        return new VisionLedgerFanOutData
        {
            Round = round, Chunks = chunks, Copies = copies, Selected = selected, Complete = complete, Unanswered = unanswered, Reason = reason
        };
    }

    private static VisionLedgerFanOutData Empty(string round, int copies)
    {
        return FanOut(round, 0, copies, 0, 0, 0);
    }

    private static string Digest(IEnumerable<VisionAnnotationRow> rows)
    {
        return VisionLabelDigest.OfPackage(rows.Select(row => row.LabelDigest));
    }

    private static void Replace(List<VisionAnnotationRow> rows, VisionAnnotationRow row)
    {
        rows[rows.FindIndex(item => item.Frame == row.Frame)] = row;
    }

    private static Guid Id(string text)
    {
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, 16));
    }

    #endregion
}
