using System.Security.Cryptography;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// What a node answers for a chunk, made as Render makes it: an images archive (a stored zip of the frames' PNGs, fixed
/// times, frame order) and a <c>render-annotations/1</c> blob, both uploaded, and the <see cref="RenderAnnotatedBatchData"/>
/// that names them, from the rig's frames instead of a render; or what a node that misbehaves makes instead (one of
/// <see cref="VisionRigBehaviours"/>).
/// </summary>
internal static class VisionRigAnswers
{
    #region Functions

    /// <summary>The chunk of a plan, as <c>Render.SplitBatched</c> makes it: a task a frame, numbered from 0 in frame order.</summary>
    /// <param name="scene">The scene's blob.</param>
    /// <param name="first">The first frame of the plan.</param>
    /// <param name="frames">The chunk's frames.</param>
    /// <returns>The chunk.</returns>
    public static RenderTaskBatchData Chunk(Guid scene, int first, IReadOnlyList<int> frames)
    {
        var options = new RenderOptionsData
        {
            Engine = RenderEngine.Cycles,
            Format = RenderFormat.EXRMultiLayer,
            ColorDepth = RenderColorDepth.Sixteen,
            ResolutionX = VisionRigFrames.SIDE,
            ResolutionY = VisionRigFrames.SIDE,
            BatchSize = frames.Count,
            PassObjectIndex = true
        };

        return new RenderTaskBatchData
        {
            SceneBlobId = scene,
            Options = options,
            Tasks = [.. frames.Select(frame => new RenderTaskData { SceneBlobId = scene, Frame = frame, TaskIndex = frame - first, Options = (RenderOptionsData)options.Clone() })]
        };
    }

    /// <summary>A node's answer for a chunk.</summary>
    /// <param name="blobs">The blob store the answer's blobs go to.</param>
    /// <param name="chunk">The chunk.</param>
    /// <param name="labelsOf">The labels of a frame on a platform.</param>
    /// <param name="platform">The platform the node renders as.</param>
    /// <param name="behaviour">What it does: one of <see cref="VisionRigBehaviours"/>.</param>
    /// <returns>The answer.</returns>
    public static async Task<RenderAnnotatedBatchData> AnswerAsync(IWitBlobService blobs, RenderTaskBatchData chunk, Func<int, int, int[]> labelsOf, int platform,
        string behaviour = VisionRigBehaviours.HONEST)
    {
        var frames = chunk.Tasks.Select(item => item.Frame).Distinct().Order().ToList();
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
            var labels = labelsOf(frame, platform);
            if (behaviour == VisionRigBehaviours.SHIFTED)
                labels = VisionRigFrames.Shifted(frame, labels);
            else if (behaviour == VisionRigBehaviours.EMPTY)
                labels = new int[labels.Length];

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
        result.ImagesBlobId = await blobs.UploadBytesAsync(archive, "images.zip");
        result.AnnotationsBlobId = await blobs.UploadBytesAsync(annotations, "annotations.jsonl");
        result.LabelDigest = VisionLabelDigest.OfPackage(rows.Select(row => row.LabelDigest));
        result.Frames = rows.Count;
        result.BlenderVersion = VisionRigFrames.BLENDER;
        return result;
    }

    #endregion
}
