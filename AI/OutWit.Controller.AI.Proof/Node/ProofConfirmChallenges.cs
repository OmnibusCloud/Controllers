using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The challenges' exports of one package of confirmations: each is fetched and unpacked once, however
/// many of the package's candidates are judged against it, and removed when the last of them was.
/// </summary>
internal sealed class ProofConfirmChallenges
{
    #region Fields

    private readonly Dictionary<string, Held> m_held = new(StringComparer.Ordinal);
    private readonly IWitBlobService m_blobs;
    private readonly string m_folder;
    private readonly ILogger m_logger;
    private int m_files;

    #endregion

    #region Constructors

    /// <summary>
    /// Counts what the package's candidates need.
    /// </summary>
    /// <param name="exports">The challenges' exports, one a candidate.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="folder">The package's folder.</param>
    /// <param name="logger">The node's log.</param>
    public ProofConfirmChallenges(IEnumerable<ProofExportBlobData> exports, IWitBlobService blobs, string folder, ILogger logger)
    {
        m_blobs = blobs;
        m_folder = folder;
        m_logger = logger;
        foreach (var export in exports)
        {
            if (!m_held.TryGetValue(KeyOf(export), out var held))
                m_held[KeyOf(export)] = held = new Held();

            held.Needed++;
        }
    }

    #endregion

    #region Functions

    /// <summary>
    /// An export's file; the first one that asks fetches it, the others wait for it.
    /// </summary>
    /// <param name="export">The export, one of those given.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The file.</returns>
    /// <exception cref="ProofPackageException">It could not be fetched, or is not what its record states; so it is for every candidate of it.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public string Get(ProofExportBlobData export, CancellationToken token)
    {
        var held = m_held[KeyOf(export)];
        lock (held)
        {
            if (held.Failure != null)
                throw new ProofPackageException(held.Failure.Code, held.Failure.Message);

            if (held.Path.Length > 0)
                return held.Path;

            var path = Path.Combine(m_folder, $"challenge-{Interlocked.Increment(ref m_files)}.ndjson");
            try
            {
                ProofExportDelivery.Fetch(m_blobs, export, path, m_logger, token);
            }
            catch (ProofPackageException refused)
            {
                held.Failure = refused;
                throw;
            }

            return held.Path = path;
        }
    }

    /// <summary>A candidate needs its challenge's export no more.</summary>
    /// <param name="export">The export.</param>
    public void Done(ProofExportBlobData export)
    {
        var held = m_held[KeyOf(export)];
        lock (held)
        {
            if (--held.Needed == 0 && held.Path.Length > 0)
                ProofNodeFolders.RemoveFile(held.Path);
        }
    }

    #endregion

    #region Tools

    /// <summary>Two records of one blob that state different things are two exports.</summary>
    private static string KeyOf(ProofExportBlobData export)
    {
        return $"{export.BlobId:N}/{export.BlobSha256}/{export.BlobBytes}/{export.Bytes}";
    }

    #endregion

    #region Held

    /// <summary>One export: how many still need it, where it is, why it is not.</summary>
    private sealed class Held
    {
        public int Needed { get; set; }

        public string Path { get; set; } = "";

        public ProofPackageException? Failure { get; set; }
    }

    #endregion
}
