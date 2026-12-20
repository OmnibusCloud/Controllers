using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// Sends exports from a node and fetches them to one, each as a packed blob of its own, held to its
/// record in both forms.
/// </summary>
internal sealed class ProofExportDelivery
{
    #region Constants

    private const string PACKED = ".zst";

    #endregion

    #region Fields

    private readonly IWitBlobService m_blobs;
    private readonly ILogger m_logger;
    private readonly IReadOnlyList<TimeSpan>? m_retries;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the delivery of a node.
    /// </summary>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="retries">The waits between the attempts of a transfer; null: a node's.</param>
    public ProofExportDelivery(IWitBlobService blobs, ILogger logger, IReadOnlyList<TimeSpan>? retries = null)
    {
        m_blobs = blobs;
        m_logger = logger;
        m_retries = retries;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Packs an export and sends it; its files are removed.
    /// </summary>
    /// <param name="export">The export.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The record of the blob and of the export in it.</returns>
    /// <exception cref="ProofPackageException">It could not be sent (<see cref="Model.ProofResultWords.UPLOAD_FAILED"/>).</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public ProofExportBlobData Send(ProofLeanExportResult export, CancellationToken token)
    {
        var packed = export.Path + PACKED;
        var (bytes, sha256) = ProofExportPacking.Pack(export.Path, packed, token);
        ProofNodeFolders.RemoveFile(export.Path);
        var blobId = ProofPackageTransfer.UploadAsync(m_blobs, packed, "an export", m_logger, token, m_retries).GetAwaiter().GetResult();
        ProofNodeFolders.RemoveFile(packed);
        return new ProofExportBlobData { BlobId = blobId, BlobSha256 = sha256, BlobBytes = bytes, Sha256 = export.Sha256, Bytes = export.Bytes };
    }

    /// <summary>
    /// Fetches an export and unpacks it. Its size is held to its record while it is written; its SHA-256 is
    /// the reader's to hold.
    /// </summary>
    /// <param name="export">The record.</param>
    /// <param name="path">The file it is unpacked into.</param>
    /// <param name="token">The job's token.</param>
    /// <exception cref="ProofPackageException">It could not be fetched, or is not what its record states.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public void Fetch(ProofExportBlobData export, string path, CancellationToken token)
    {
        var packed = ProofPackageTransfer.DownloadAsync(m_blobs, export.BlobId, export.BlobBytes, "an export", m_logger, token, m_retries).GetAwaiter().GetResult();
        ProofPackageRules.EnsureFile(packed, export.BlobBytes, export.BlobSha256, "an export's blob");
        ProofExportPacking.Unpack(packed, path, export.Bytes, token);
    }

    /// <summary>
    /// Whether a record names an export a node takes: a blob, its digests, sizes within the bounds.
    /// </summary>
    /// <param name="export">The record.</param>
    /// <returns>True when it does.</returns>
    public static bool IsWellFormed(ProofExportBlobData? export)
    {
        return export != null && export.BlobId != Guid.Empty && ProofPackageCodec.IsDigest(export.BlobSha256) && ProofPackageCodec.IsDigest(export.Sha256)
               && export.Bytes is > 0 and <= ProofExportPacking.MAX_EXPORT_BYTES && export.BlobBytes is > 0 and <= ProofExportPacking.MAX_EXPORT_BYTES;
    }

    #endregion
}
