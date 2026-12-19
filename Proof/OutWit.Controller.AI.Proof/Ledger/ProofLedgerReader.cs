using System.IO.Compression;
using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// The records of one fan-out, read once from the first to the last: one is in memory at a time. They stand in
/// the order of their index, so several fan-outs are read side by side (<see cref="At"/>). The blob is held to
/// the size and the digest the ledger names before anything of it is read, and to its order and its number
/// while it is.
/// </summary>
internal sealed class ProofLedgerReader : IDisposable
{
    #region Constants

    /// <summary>The most bytes of a record: four answers at the most, none longer than a frame of a node's result.</summary>
    public const int MAX_RECORD_BYTES = 64 << 20;

    #endregion

    #region Fields

    private readonly string m_word;

    private readonly int m_records;

    private readonly FileStream? m_file;

    private readonly BrotliStream? m_stream;

    private ProofLedgerRecordData? m_next;

    private int m_read;

    #endregion

    #region Constructors

    private ProofLedgerReader(string word, int records, string path)
    {
        m_word = word;
        m_records = records;
        if (records == 0)
            return;

        m_file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
        try
        {
            ProofPackageCodec.ReadHeader(m_file, ProofPackageKind.Records);
            m_stream = new BrotliStream(m_file, CompressionMode.Decompress);
            m_next = Read();
        }
        catch (InvalidDataException exception)
        {
            Dispose();
            throw Damaged(word, exception);
        }
    }

    #endregion

    #region Functions

    /// <summary>
    /// Opens the records of a fan-out.
    /// </summary>
    /// <param name="section">The fan-out as the ledger has it; null when it was not taken in yet: it has no records.</param>
    /// <param name="blobs">The server's blobs.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="InvalidOperationException">The blob is not the one the ledger names, or is no records.</exception>
    public static async Task<ProofLedgerReader> OpenAsync(ProofLedgerSectionData? section, IWitBlobService blobs)
    {
        if (section == null || section.Entries == 0)
            return new ProofLedgerReader(section?.Word ?? "", 0, "");

        try
        {
            var path = await blobs.GetLocalPathAsync(section.BlobId).ConfigureAwait(false);
            ProofPackageRules.EnsureFile(path, section.Bytes, section.Sha256, "the blob with the records");
            return new ProofLedgerReader(section.Word, section.Entries, path);
        }
        catch (ProofPackageException refused)
        {
            throw Damaged(section.Word, refused);
        }
    }

    /// <summary>Reads the next record.</summary>
    /// <returns>The record; null behind the last one.</returns>
    /// <exception cref="InvalidOperationException">The records are not whole, or not in their order.</exception>
    public ProofLedgerRecordData? Next()
    {
        var record = m_next;
        if (record == null)
            return null;

        try
        {
            m_next = Read();
        }
        catch (InvalidDataException exception)
        {
            throw Damaged(m_word, exception);
        }

        return m_next != null && m_next.Index <= record.Index ? throw Damaged(m_word, new InvalidDataException("the records are not in their order")) : record;
    }

    /// <summary>
    /// Reads the record of an index, and passes over those before it. Asked with ascending indices.
    /// </summary>
    /// <param name="index">The index.</param>
    /// <returns>The record; null when the fan-out did not ask for the entry.</returns>
    /// <exception cref="InvalidOperationException">The records are not whole, or not in their order.</exception>
    public ProofLedgerRecordData? At(int index)
    {
        while (m_next != null && m_next.Index < index)
            Next();

        return m_next?.Index == index ? Next() : null;
    }

    #endregion

    #region Tools

    private ProofLedgerRecordData? Read()
    {
        if (ProofPackageCodec.ReadFrame(m_stream!, MAX_RECORD_BYTES) is not { } image)
            return m_read == m_records ? null : throw new InvalidDataException("it holds fewer records than the ledger names");

        if (m_read++ == m_records)
            throw new InvalidDataException("it holds more records than the ledger names");

        try
        {
            return MemoryPackSerializer.Deserialize<ProofLedgerRecordData>(image) ?? throw new InvalidDataException("a record is empty");
        }
        catch (Exception exception) when (exception is not (InvalidDataException or OutOfMemoryException))
        {
            throw new InvalidDataException("a record is not of this controller's form");
        }
    }

    private static InvalidOperationException Damaged(string word, Exception why)
    {
        return new InvalidOperationException($"The records of '{word}' in the run's ledger cannot be used: {why.Message}.", why);
    }

    #endregion

    #region IDisposable

    /// <summary>Closes the file.</summary>
    public void Dispose()
    {
        m_stream?.Dispose();
        m_file?.Dispose();
    }

    #endregion
}
