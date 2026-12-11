using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The rig's <c>Render.FrameBatch.Annotated</c> on a node: for the chunk it is given it writes what Render writes, an
/// images archive and a <c>render-annotations/1</c> blob, uploads both and returns <see cref="RenderAnnotatedBatchData"/>,
/// from the rig's frames instead of a render (<see cref="VisionRigAnswers"/>). Which machine it runs as is the nodes manager's (<see cref="VisionRigNodes.Current"/>), and so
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
        var result = await VisionRigAnswers.AnswerAsync(BlobService, chunk, scenario.LabelsOf, scenario.Nodes[node].Platform, behaviour);

        scenario.Answers.Enqueue(new VisionRigAnswer(node, frames[0], behaviour, result));
        if (behaviour == VisionRigBehaviours.LOST)
            scenario.Lose(result);

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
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
