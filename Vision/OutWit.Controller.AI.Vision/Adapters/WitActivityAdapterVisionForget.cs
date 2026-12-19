using System.Collections;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Forget</c>: empties a collection of what the nodes returned, the variable it is given, which
/// the call is assigned back to. The variable is set to an empty list the way every collection is set
/// (<see cref="VisionAdapterTools.TrySetList{T}"/>), and read back: a variable that does not take the value is not told
/// apart by the pool.
/// </summary>
internal sealed class WitActivityAdapterVisionForget : WitActivityAdapterFunction<WitActivityVisionForget>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionForget(IWitProcessingManager processingManager, ILogger logger)
        : base(processingManager, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override Task Process(WitActivityVisionForget activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        // The variable it is given is the one it empties: a call assigned to another would leave the results where they were.
        if (!string.Equals(activity.Answers?.Reference, activity.ReturnReference, StringComparison.Ordinal))
            throw new InvalidOperationException("Vision.Forget empties the variable it is given: the call is assigned back to that variable.");

        if (!pool.TryGetObject(activity.Answers, out var answers) || answers is not IEnumerable<RenderAnnotatedBatchData?>)
            throw new InvalidOperationException("Failed to get parameter 'Answers': Vision.Forget empties a collection of what the nodes returned.");

        if (!VisionAdapterTools.TrySetList(pool, activity.ReturnReference, Array.Empty<RenderAnnotatedBatchData?>())
            || !pool.TryGetObject(activity.ReturnReference, out var emptied) || emptied is not ICollection { Count: 0 })
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");

        return Task.CompletedTask;
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionForget CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionForget { Answers = VisionAdapterTools.Reference(parameters, 0, "Answers") };
    }

    #endregion
}
