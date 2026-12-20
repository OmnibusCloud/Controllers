using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Coco;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Assemble</c>: the dataset, as a collection of blobs. First <c>dataset.json</c>
/// (<c>vision-dataset/1</c>); then, for every shard in frame order, the images archive a node made, by its id (never
/// repacked, never uploaded again), and the shard's COCO file, written here from the settled answer's rows: its own
/// frames that are in the dataset, nothing else. A COCO file's date is the day the server assembled the dataset.
/// </summary>
internal sealed class WitActivityAdapterVisionAssemble : WitActivityAdapterFunction<WitActivityVisionAssemble>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionAssemble(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionAssemble activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var ledger = await VisionAdapterTools.LedgerAsync(BlobService, VisionAdapterTools.Blob(pool, activity.Ledger, "Ledger"));
        var completed = DateOnly.FromDateTime(DateTime.UtcNow);
        var cancellation = ProcessingManager.CancellationToken(status.JobId);

        var digests = new Dictionary<int, string>();
        var shards = new List<Guid?>();
        foreach (var chunk in VisionDocuments.Shards(ledger))
        {
            cancellation.ThrowIfCancellationRequested();

            var coco = VisionCocoWriter.Write(ledger.Manifest, await RowsAsync(chunk), ControllerBuildInfo.VERSION, completed);
            var name = VisionDocumentWords.AnnotationsFile(VisionDocumentWords.ShardName(chunk.Index));
            digests[chunk.Index] = VisionLabelDigest.Hex(SHA256.HashData(coco));
            shards.Add(chunk.ImagesBlobId);
            shards.Add(await BlobService.UploadBytesAsync(coco, name));
        }

        var dataset = await BlobService.UploadBytesAsync(VisionDocumentWriter.Dataset(VisionDocuments.Dataset(ledger, digests)), VisionDocumentWords.DATASET_FILE);
        Logger.LogInformation("Vision.Assemble: {Shards} shard(s), {Bytes} byte(s) of images", digests.Count, VisionDocuments.Shards(ledger).Sum(chunk => chunk.ImagesBytes));

        if (!VisionAdapterTools.TrySetList<Guid?>(pool, activity.ReturnReference, [dataset, .. shards]))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Tools

    /// <summary>The rows of a shard's frames that are in the dataset, read from the settled answer's blob and held to the digest the ledger has.</summary>
    private async Task<List<VisionAnnotationRow>> RowsAsync(VisionLedgerChunkData chunk)
    {
        var bytes = await VisionBlobFile.ReadAsync(BlobService, chunk.AnnotationsBlobId, File.ReadAllBytes);
        if (!string.Equals(VisionLabelDigest.Hex(SHA256.HashData(bytes)), chunk.AnnotationsSha256, StringComparison.Ordinal))
            throw new InvalidOperationException($"The annotations of {VisionDocumentWords.ShardName(chunk.Index)} are not the ones the ledger settled.");

        var reading = VisionAnnotationsReader.ReadBlob(bytes);
        if (!reading.Taken)
            throw new InvalidOperationException($"The annotations of {VisionDocumentWords.ShardName(chunk.Index)} do not hold ({reading.Word}).");

        var ok = chunk.Frames.Where(frame => frame.Status == VisionRunWords.OK).Select(frame => frame.Frame).ToHashSet();
        return [.. reading.Rows.Where(row => ok.Contains(row.Frame))];
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionAssemble CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionAssemble { Ledger = VisionAdapterTools.Reference(parameters, 0, "Ledger") };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
