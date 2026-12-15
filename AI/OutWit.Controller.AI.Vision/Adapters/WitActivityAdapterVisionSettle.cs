using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Settle</c>: the four fan-outs are read (every annotations blob and every archive held to what
/// Render writes), every chunk is settled by its copies, and the run's ledger is written as a blob
/// (<see cref="VisionSettlement.Settle"/>), with the samples the template's inventory sets where the options leave
/// them to the scene. A call of ten arguments (Vision.Scripts 1.0.0) has no recheck round and no inventory.
/// </summary>
internal sealed class WitActivityAdapterVisionSettle : WitActivityAdapterFunction<WitActivityVisionSettle>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionSettle(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionSettle activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        var (manifest, manifestBytes) = await VisionAdapterTools.ManifestAsync(BlobService, VisionAdapterTools.Blob(pool, activity.Manifest, "Manifest"));
        var options = VisionRunOptions.Runnable(VisionAdapterTools.Options(pool, activity.Options));
        var plan = new VisionPlan(VisionAdapterTools.Chunks(pool, activity.Chunks, "Chunks"));
        var context = new VisionIntakeContext(BlobService);

        var main = await VisionSettlement.ReadMainAsync(plan, VisionAdapterTools.Answers(pool, activity.Answers, "Answers"), context, cancellation);
        var repair = await VisionSettlement.ReadRepairAsync(plan, VisionAdapterTools.Chunks(pool, activity.Repairs, "Repairs"),
            VisionAdapterTools.Answers(pool, activity.Repaired, "Repaired"), context, cancellation);
        var recheck = await VisionAdapterTools.RecheckAsync(plan, pool, activity.Rechecks, activity.Rechecked, context, cancellation);
        var dispute = await VisionSettlement.ReadDisputeAsync(plan, VisionAdapterTools.Chunks(pool, activity.Disputes, "Disputes"),
            VisionAdapterTools.Answers(pool, activity.Settled, "Settled"), context, cancellation);

        var ledger = VisionSettlement.Settle(new VisionRunInput
        {
            Plan = plan,
            Main = main,
            Repair = repair,
            Recheck = recheck,
            Dispute = dispute,
            Rate = VisionAdapterTools.Rate(pool, activity.Rate),
            SceneSamples = SceneSamples(pool, activity.Inventory),
            Manifest = manifest,
            Options = options,
            RenderOptions = VisionRunOptions.RenderOptionsOf(options),
            Versions = VisionVersions.Of(),
            TemplateSha256 = await VisionAdapterTools.Sha256Async(BlobService, VisionAdapterTools.Blob(pool, activity.Blend, "Blend")),
            ManifestSha256 = VisionLabelDigest.Hex(SHA256.HashData(manifestBytes))
        });

        var chunks = ledger.Chunks;
        Logger.LogInformation(
            "Vision.Settle: {Chunks} chunk(s), {Settled} settled; {Disputes} dispute(s), {Resolved} resolved; {Lies} lie(s); {Repairs} repair(s); {Refused} result(s) refused, {Faults} node fault(s); sampling {Sampling}; binding {Binding}",
            chunks.Count, chunks.Count(chunk => chunk.Assurance.Length > 0), chunks.Count(chunk => chunk.DisputeCause.Length > 0),
            chunks.Count(chunk => chunk.DisputeOutcome == VisionRunWords.RESOLVED), chunks.Sum(chunk => chunk.Answers.Count(answer => answer.Lie)),
            chunks.Count(chunk => chunk.RepairReason.Length > 0), ledger.Rejected.Sum(count => count.Count), ledger.NodeFaults.Sum(count => count.Count), ledger.Sampling, ledger.Binding);
        VisionAdapterTools.LogReads(Logger, "Vision.Settle", context.Reads);

        VisionAdapterTools.Set(pool, activity.ReturnReference, await VisionAdapterTools.UploadLedgerAsync(BlobService, ledger));
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionSettle CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 10, 13);
        var rechecks = parameters.Length == 13;
        var at = rechecks ? 2 : 0;
        return new WitActivityVisionSettle
        {
            Blend = VisionAdapterTools.Reference(parameters, 0, "Blend"),
            Manifest = VisionAdapterTools.Reference(parameters, 1, "Manifest"),
            Options = VisionAdapterTools.Reference(parameters, 2, "Options"),
            Chunks = VisionAdapterTools.Reference(parameters, 3, "Chunks"),
            Answers = VisionAdapterTools.Reference(parameters, 4, "Answers"),
            Repairs = VisionAdapterTools.Reference(parameters, 5, "Repairs"),
            Repaired = VisionAdapterTools.Reference(parameters, 6, "Repaired"),
            Rechecks = rechecks ? VisionAdapterTools.Reference(parameters, 7, "Rechecks") : null,
            Rechecked = rechecks ? VisionAdapterTools.Reference(parameters, 8, "Rechecked") : null,
            Disputes = VisionAdapterTools.Reference(parameters, 7 + at, "Disputes"),
            Settled = VisionAdapterTools.Reference(parameters, 8 + at, "Settled"),
            Rate = VisionAdapterTools.Reference(parameters, 9 + at, "Rate"),
            Inventory = rechecks ? VisionAdapterTools.Reference(parameters, 12, "Inventory") : null
        };
    }

    #endregion

    #region Tools

    /// <summary>
    /// The Cycles samples the template's inventory sets; null for a call without an inventory, and for an inventory
    /// without the scene's settings (a Render before 1.24.0) or one that is not what <c>Render.ValidateBlend</c> writes:
    /// the documents then say the samples as asked.
    /// </summary>
    private int? SceneSamples(IWitVariablesCollection pool, IWitReference? reference)
    {
        if (reference == null)
            return null;

        try
        {
            return WitActivityAdapterVisionPreflight.Inventory(VisionAdapterTools.Text(pool, reference, "Inventory")).CyclesSamples;
        }
        catch (InvalidOperationException exception)
        {
            Logger.LogWarning("Vision.Settle: the inventory does not say the scene's samples ({Reason}); the documents say them as asked", exception.Message);
            return null;
        }
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
