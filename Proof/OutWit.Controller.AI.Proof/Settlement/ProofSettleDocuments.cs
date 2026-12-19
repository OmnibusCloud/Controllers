using System.Text.Json;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The four documents of a run as files of the server's own, until they are blobs: written, read back and held to
/// each other by the same rules anyone can hold them to (<see cref="ProofDocumentsValidator"/>), and stored only
/// when they hold. The results are read a line at a time, so their size is no matter of memory here.
/// </summary>
internal sealed class ProofSettleDocuments : IDisposable
{
    #region Constants

    /// <summary>
    /// The most bytes of a document: the platform takes a blob of the server's in one piece, which is one array at
    /// the most. A million rows are some 600 MB when few of them carry a message, and can be more when most do.
    /// </summary>
    public const long MAX_DOCUMENT_BYTES = 0x7FFFFFC7;

    /// <summary>The violations a failed run names; the rest are counted.</summary>
    private const int NAMED = 5;

    private const int BUFFER_BYTES = 1 << 20;

    #endregion

    #region Fields

    private readonly string m_folder;

    private readonly long m_limit;

    #endregion

    #region Constructors

    /// <summary>Makes a run's documents.</summary>
    /// <param name="folder">A folder of the caller's own.</param>
    /// <param name="limit">The most bytes of one of them (<see cref="MAX_DOCUMENT_BYTES"/>).</param>
    public ProofSettleDocuments(string folder, long limit = MAX_DOCUMENT_BYTES)
    {
        m_folder = Path.Combine(folder, $"{Guid.NewGuid():N}");
        m_limit = limit;
        Directory.CreateDirectory(m_folder);
    }

    #endregion

    #region Functions

    /// <summary>Opens a document to be written.</summary>
    /// <param name="word">Its word.</param>
    /// <returns>The file.</returns>
    /// <exception cref="IOException">The file could not be made.</exception>
    public FileStream Create(string word)
    {
        return new FileStream(PathOf(word), FileMode.Create, FileAccess.Write, FileShare.None, BUFFER_BYTES);
    }

    /// <summary>Holds a document to the size a blob can have, as it is written: a run with too much to say is told so before the rest is read.</summary>
    /// <param name="word">Its word.</param>
    /// <param name="bytes">Its bytes so far.</param>
    /// <exception cref="InvalidOperationException">It is larger.</exception>
    public void EnsureSize(string word, long bytes)
    {
        if (bytes > m_limit)
            throw new InvalidOperationException($"The run's document '{word}' is larger than the platform can keep as one blob ({m_limit} bytes): check the set in two parts or more.");
    }

    /// <summary>Reads the documents back and holds them to each other.</summary>
    /// <param name="cancellation">The job's cancellation, looked at before every row.</param>
    /// <returns>The alarms the integrity document raises.</returns>
    /// <exception cref="InvalidOperationException">They do not hold: a fault of the controller's, in words.</exception>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public IReadOnlyList<string> Hold(CancellationToken cancellation)
    {
        using var report = Read(ProofRunDocuments.REPORT);
        using var integrity = Read(ProofRunDocuments.INTEGRITY);
        using var provenance = Read(ProofRunDocuments.PROVENANCE);
        var violations = ProofDocumentsValidator.CheckRun(Rows(cancellation), report.RootElement, integrity.RootElement, provenance.RootElement);
        if (violations.Count > 0)
            throw new InvalidOperationException($"The run's documents do not hold together, which is a fault of the controller and not of the set: {string.Join("; ", violations.Take(NAMED).Select(violation => violation.Detail))}"
                                                + (violations.Count > NAMED ? $"; and {violations.Count - NAMED} more." : "."));

        return [.. integrity.RootElement.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()!)];
    }

    /// <summary>Stores the documents.</summary>
    /// <param name="blobs">The server's blobs.</param>
    /// <returns>The documents, in the order of <see cref="ProofRunDocuments.ALL"/>.</returns>
    /// <exception cref="InvalidOperationException">One is larger than a blob can be.</exception>
    /// <exception cref="IOException">A file could not be read.</exception>
    public async Task<List<ProofLedgerDocumentData>> StoreAsync(IWitBlobService blobs)
    {
        // Every size is looked at before the first is stored: a blob cannot be taken back.
        foreach (var word in ProofRunDocuments.ALL)
            EnsureSize(word, new FileInfo(PathOf(word)).Length);

        var stored = new List<ProofLedgerDocumentData>();
        foreach (var word in ProofRunDocuments.ALL)
        {
            var path = PathOf(word);
            stored.Add(new ProofLedgerDocumentData
            {
                Word = word,
                Sha256 = ProofPackageCodec.HashFile(path),
                Bytes = new FileInfo(path).Length,
                BlobId = await blobs.UploadFileAsync(path).ConfigureAwait(false)
            });
        }

        return stored;
    }

    #endregion

    #region Tools

    private IEnumerable<JsonElement> Rows(CancellationToken cancellation)
    {
        // Every row ends with a line feed and holds none: the reader gives it as it was written.
        foreach (var line in File.ReadLines(PathOf(ProofRunDocuments.RESULTS)))
        {
            cancellation.ThrowIfCancellationRequested();
            using var row = JsonDocument.Parse(line);
            yield return row.RootElement;
        }
    }

    private JsonDocument Read(string word)
    {
        using var stream = File.OpenRead(PathOf(word));
        return JsonDocument.Parse(stream);
    }

    private string PathOf(string word)
    {
        return Path.Combine(m_folder, ProofRunDocuments.FileName(word));
    }

    #endregion

    #region IDisposable

    /// <summary>Removes the files.</summary>
    public void Dispose()
    {
        ProofNodeFolders.Remove(m_folder);
    }

    #endregion
}
