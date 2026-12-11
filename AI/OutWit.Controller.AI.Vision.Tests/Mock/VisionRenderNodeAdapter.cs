using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The rig's <c>Render.FrameBatch.Annotated</c> on a node: for the chunk it is given it writes what Render writes, an
/// images archive (a stored zip of the frames' PNGs, fixed times, frame order) and a <c>render-annotations/1</c> blob,
/// uploads both and returns <see cref="RenderAnnotatedBatchData"/>, from the rig's frames (<see cref="VisionRigFrames"/>)
/// instead of a render. Which machine it runs as is the nodes manager's (<see cref="VisionRigNodes.Current"/>), and so
/// are the platform it renders as and what it does (<see cref="VisionRigScenario"/>).
/// </summary>
/// <typeparam name="TActivity">Render's activity type, found at run time.</typeparam>
internal sealed class VisionRenderNodeAdapter<TActivity> : WitActivityAdapterFunction<TActivity>
    where TActivity : WitActivityFunction
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The node's processing manager.</param>
    /// <param name="blobService">The blob store the rig's host and nodes share.</param>
    /// <param name="logger">The logger.</param>
    public VisionRenderNodeAdapter(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(TActivity activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var task = typeof(TActivity).GetProperty("Task")?.GetValue(activity) as IWitParameter;
        if (!pool.TryGetValue(task, out RenderTaskBatchData? chunk) || chunk == null)
            throw new InvalidOperationException("The rig's node got no chunk.");

        var scenario = VisionRigScenario.Current;
        var node = VisionRigNodes.Current ?? throw new InvalidOperationException("The rig's node does not know which machine it is.");
        var frames = chunk.Tasks.Select(item => item.Frame).Distinct().Order().ToList();
        var behaviour = scenario.BehaviourOf(node, frames[0]);
        var result = await AnswerAsync(chunk, frames, scenario, scenario.Nodes[node].Platform, behaviour);

        scenario.Answers.Enqueue(new VisionRigAnswer(node, frames[0], behaviour, result));
        if (behaviour == VisionRigBehaviours.LOST)
            scenario.Lose(result);

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Tools

    private async Task<RenderAnnotatedBatchData> AnswerAsync(RenderTaskBatchData chunk, List<int> frames, VisionRigScenario scenario, int platform, string behaviour)
    {
        var result = new RenderAnnotatedBatchData
        {
            SceneBlobId = chunk.SceneBlobId,
            FirstFrame = frames[0],
            LastFrame = frames[^1],
            TaskIndex = chunk.Tasks[0].TaskIndex,
            ReaderVersion = VisionRigFrames.READER
        };

        if (behaviour == VisionRigBehaviours.FAULT)
        {
            result.Fault = RenderAnnotatedFault.BLENDER_FAILED;
            return result;
        }

        // Another chunk's frames: the one before, or the next one for a run's first chunk. Render numbers the tasks of a
        // plan by frame, so that chunk's first task is as many tasks away.
        var rendered = frames;
        var offset = frames[0] > frames.Count ? -frames.Count : frames.Count;
        if (behaviour is VisionRigBehaviours.FOREIGN_ROWS or VisionRigBehaviours.FOREIGN_NAME)
            rendered = [.. frames.Select(frame => frame + offset)];

        if (behaviour == VisionRigBehaviours.FOREIGN_NAME)
        {
            result.TaskIndex += offset;
            result.FirstFrame = rendered[0];
            result.LastFrame = rendered[^1];
        }

        var rows = new List<VisionAnnotationRow>();
        var entries = new List<(string Name, byte[] Data)>();
        foreach (var frame in rendered)
        {
            var labels = scenario.LabelsOf(frame, platform);
            if (behaviour == VisionRigBehaviours.SHIFTED)
                labels = VisionRigFrames.Shifted(frame, labels);

            var png = VisionRigFrames.Png(frame, platform);
            var row = VisionRigFrames.Row(frame, labels, png);
            rows.Add(row);
            entries.Add((row.Image!, png));
        }

        var knobs = behaviour == VisionRigBehaviours.BROKEN_ARCHIVE ? new VisionTestArchiveKnobs { ExtraField = true } : null;
        var archive = VisionTestArchive.Zip(entries, knobs);
        var annotations = VisionTestRows.Blob(rows);

        result.ImagesSha256 = Convert.ToHexStringLower(SHA256.HashData(archive));
        result.AnnotationsSha256 = Convert.ToHexStringLower(SHA256.HashData(annotations));
        result.ImagesBlobId = await BlobService.UploadBytesAsync(archive, "images.zip");
        result.AnnotationsBlobId = await BlobService.UploadBytesAsync(annotations, "annotations.jsonl");
        result.LabelDigest = VisionLabelDigest.OfPackage(rows.Select(row => row.LabelDigest));
        result.Frames = rows.Count;
        result.BlenderVersion = VisionRigFrames.BLENDER;
        return result;
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override TActivity CreateActivity(IWitParameter[] parameters)
    {
        throw new NotSupportedException("The rig's node runs the activities the host compiled; it parses none.");
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
