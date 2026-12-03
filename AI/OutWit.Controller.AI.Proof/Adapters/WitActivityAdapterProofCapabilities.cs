using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// <c>Proof.Capabilities</c> on the host: the capabilities document as a blob (<see cref="ProofCapabilities"/>,
/// <see cref="ProofCapabilitiesWriter"/>), with the pool in totals when the host can say them.
/// </summary>
internal sealed class WitActivityAdapterProofCapabilities : WitActivityAdapterFunction<WitActivityProofCapabilities>
{
    #region Constants

    private const string BLOB_NAME = "proof-capabilities.json";

    #endregion

    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services: its nodes manager, when it has one.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofCapabilities(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Writes the document and stores it.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the blob is stored.</returns>
    protected override async Task Process(WitActivityProofCapabilities activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        using var stream = new MemoryStream();
        ProofCapabilitiesWriter.Write(stream, ProofCapabilities.Of(await ProofPool.SummarizeAsync(Services, Logger)));

        var blobId = await BlobService.UploadBytesAsync(stream.ToArray(), BLOB_NAME);
        if (!pool.TrySetValue(activity.ReturnReference, blobId))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: no parameter.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofCapabilities CreateActivity(IWitParameter[] parameters)
    {
        ProofAdapterTools.References(parameters, Logger);
        return new WitActivityProofCapabilities();
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    private IServiceProvider Services { get; }

    #endregion
}
