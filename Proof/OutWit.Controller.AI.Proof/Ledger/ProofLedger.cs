using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// The ledger of a run as the server's activities use it. It is one small blob written anew by every intake,
/// which names a blob of records for every fan-out taken in; a fan-out's records are written once and only named
/// by the ledgers after it, so a run keeps each answer once and not once a fan-out. An activity that is run again
/// over the same ledger finds it as it was.
/// </summary>
internal sealed class ProofLedger
{
    #region Constants

    /// <summary>The bytes of the samples' seed.</summary>
    public const int SEED_BYTES = 32;

    private const string FILE = "proof-ledger.bin";

    private const string RECORDS = "proof-records.bin";

    #endregion

    #region Fields

    private readonly IWitBlobService m_blobs;

    #endregion

    #region Constructors

    private ProofLedger(ProofLedgerData data, IWitBlobService blobs)
    {
        Data = data;
        m_blobs = blobs;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Begins a run: the set and the options it is checked with, held to what a run can have.
    /// </summary>
    /// <param name="items">The item set.</param>
    /// <param name="options">The options as given.</param>
    /// <param name="blobs">The server's blobs.</param>
    /// <returns>The ledger, not stored yet.</returns>
    /// <exception cref="InvalidOperationException">A run with these options does not start: the words say why.</exception>
    public static ProofLedger Begin(Guid items, ProofCheckOptionsData options, IWitBlobService blobs)
    {
        ProofPlanOptions.EnsureRunnable(options);
        return new ProofLedger(new ProofLedgerData { Version = ControllerBuildInfo.VERSION, ItemsBlobId = items, Options = ProofCheckOptionsRules.Resolve(options) }, blobs);
    }

    /// <summary>Opens a ledger.</summary>
    /// <param name="blobId">Its blob.</param>
    /// <param name="blobs">The server's blobs.</param>
    /// <returns>The ledger.</returns>
    /// <exception cref="InvalidOperationException">The blob is no ledger this version of the controller wrote.</exception>
    public static async Task<ProofLedger> OpenAsync(Guid blobId, IWitBlobService blobs)
    {
        return new ProofLedger(ProofLedgerFile.Read(await blobs.GetLocalPathAsync(blobId).ConfigureAwait(false)), blobs);
    }

    /// <summary>Stores the ledger as a blob of its own.</summary>
    /// <param name="folder">A folder of the caller's own; the file is made in it and removed.</param>
    /// <returns>The blob.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    public async Task<Guid> StoreAsync(string folder)
    {
        var path = Path.Combine(folder, $"{Guid.NewGuid():N}-{FILE}");
        try
        {
            ProofLedgerFile.Write(path, Data);
            return await m_blobs.UploadFileAsync(path).ConfigureAwait(false);
        }
        finally
        {
            ProofNodeFolders.RemoveFile(path);
        }
    }

    /// <summary>
    /// Adds a fan-out that was taken in: its records become a blob, and with the repairs the seed of the samples is
    /// drawn, which no machine can have known while it answered.
    /// </summary>
    /// <param name="section">What the fan-out came to.</param>
    /// <param name="records">The file with its records.</param>
    /// <returns>A task that ends when the records are stored; the ledger itself is stored by <see cref="StoreAsync"/>.</returns>
    /// <exception cref="InvalidOperationException">The fan-out is not the run's next.</exception>
    /// <exception cref="IOException">The file could not be read.</exception>
    public async Task AddAsync(ProofLedgerSectionData section, string records)
    {
        EnsureNext(ProofFanOut.Of(section.Word)!);

        // A fan-out with nothing to send has no records, and no blob.
        if (section.Entries > 0)
        {
            section.Sha256 = ProofPackageCodec.HashFile(records);
            section.Bytes = new FileInfo(records).Length;
            section.BlobId = await m_blobs.UploadFileAsync(records).ConfigureAwait(false);
        }

        Data.Sections.Add(section);
        if (section.Word == ProofFanOut.REPAIRS.Word)
            Data.Seed = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SEED_BYTES));
    }

    /// <summary>
    /// Holds a fan-out to the run's order: each is planned and taken in once every one before it was.
    /// </summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <exception cref="InvalidOperationException">It is not the next.</exception>
    public void EnsureNext(ProofFanOut fanOut)
    {
        if (Data.Documents.Count > 0)
            throw new InvalidOperationException($"The run is settled: '{fanOut.Word}' is no more to be planned or taken in.");

        if (fanOut.Place != Data.Sections.Count)
            throw new InvalidOperationException(Data.Sections.Count == ProofFanOut.ALL.Count
                ? $"Every fan-out of the run is in: '{fanOut.Word}' is no more to be planned or taken in."
                : $"The run's next fan-out is '{ProofFanOut.ALL[Data.Sections.Count].Word}', not '{fanOut.Word}'.");
    }

    /// <summary>Holds a run to having every fan-out in and no document yet: then it can be settled.</summary>
    /// <exception cref="InvalidOperationException">One is missing, or it was settled.</exception>
    public void EnsureWhole()
    {
        if (Data.Documents.Count > 0)
            throw new InvalidOperationException("The run is settled already.");

        if (Data.Sections.Count < ProofFanOut.ALL.Count)
            throw new InvalidOperationException($"The run cannot be settled yet: its next fan-out is '{ProofFanOut.ALL[Data.Sections.Count].Word}'.");
    }

    /// <summary>
    /// Settles the run: from here on the ledger names its documents, and no fan-out and no answer. The submitter of a
    /// finished job can read its variables, and the documents are what there is to read.
    /// </summary>
    /// <param name="documents">The documents, in the order of <see cref="ProofRunDocuments.ALL"/>.</param>
    /// <exception cref="InvalidOperationException">A fan-out is missing, or the run was settled.</exception>
    public void Settle(IReadOnlyList<ProofLedgerDocumentData> documents)
    {
        EnsureWhole();
        Data.Sections = [];
        Data.Documents = [.. documents];
    }

    /// <summary>A document of a settled run.</summary>
    /// <param name="word">Its word.</param>
    /// <returns>The document.</returns>
    /// <exception cref="InvalidOperationException">The run was not settled.</exception>
    public ProofLedgerDocumentData Document(string word)
    {
        return Data.Documents.Find(document => document.Word == word) ?? throw new InvalidOperationException("The run is not settled yet: it has no documents before 'Proof.Settle'.");
    }

    /// <summary>A fan-out as it was taken in.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <returns>What it came to; null when it was not taken in yet.</returns>
    public ProofLedgerSectionData? Section(ProofFanOut fanOut)
    {
        return fanOut.Place < Data.Sections.Count ? Data.Sections[fanOut.Place] : null;
    }

    /// <summary>Opens the records of a fan-out.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <returns>The reader; it has none when the fan-out was not taken in yet.</returns>
    /// <exception cref="InvalidOperationException">The records are not those the ledger names.</exception>
    public Task<ProofLedgerReader> ReadAsync(ProofFanOut fanOut)
    {
        return ProofLedgerReader.OpenAsync(Section(fanOut), m_blobs);
    }

    /// <summary>The file the records of a fan-out are written to while it is taken in.</summary>
    /// <param name="folder">A folder of the caller's own.</param>
    /// <returns>The path.</returns>
    public static string RecordsPath(string folder)
    {
        return Path.Combine(folder, $"{Guid.NewGuid():N}-{RECORDS}");
    }

    #endregion

    #region Properties

    /// <summary>What the ledger says.</summary>
    public ProofLedgerData Data { get; }

    #endregion
}
