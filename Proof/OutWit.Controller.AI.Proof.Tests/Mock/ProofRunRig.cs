using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The server's side of a run without an engine: its blobs, a folder for its working files, and the functions the
/// activities call, with what comes back made by the test.
/// </summary>
internal sealed class ProofRunRig : IDisposable
{
    #region Fields

    private readonly string m_root;

    #endregion

    #region Constructors

    /// <summary>Makes the server's side of a run.</summary>
    /// <param name="options">The run's options; null: the defaults.</param>
    public ProofRunRig(ProofCheckOptionsData? options = null)
    {
        m_root = Path.Combine(Path.GetTempPath(), $"proof-run-{Guid.NewGuid():N}");
        Folder = Directory.CreateDirectory(Path.Combine(m_root, "work")).FullName;
        Blobs = new ProofTestBlobService(Path.Combine(m_root, "blobs"));
        Options = ProofCheckOptionsRules.Resolve(options ?? new ProofCheckOptionsData());
    }

    #endregion

    #region Functions

    /// <summary>Makes a package of a fan-out, as its plan does.</summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="entries">The entries.</param>
    /// <param name="index">An entry's index.</param>
    /// <returns>The reference.</returns>
    public Task<ProofBatchData> PackageAsync<T>(ProofFanOut fanOut, IReadOnlyCollection<T> entries, Func<T, int> index) where T : class
    {
        return ProofPackages.PublishAsync(Blobs, Folder, fanOut.Entries, fanOut.Verification, entries, index, Options);
    }

    /// <summary>Makes a package of items.</summary>
    /// <param name="items">The items.</param>
    /// <param name="fanOut">The fan-out; null: the first.</param>
    /// <returns>The reference.</returns>
    public Task<ProofBatchData> PackageAsync(IReadOnlyCollection<ProofItemData> items, ProofFanOut? fanOut = null)
    {
        return PackageAsync(fanOut ?? ProofFanOut.ITEMS, items, item => item.Index);
    }

    /// <summary>Makes what a node returns for a package: its rows as a blob, and the reference to it.</summary>
    /// <typeparam name="T">What a row is.</typeparam>
    /// <param name="kind">What the blob is said to hold.</param>
    /// <param name="ticket">The ticket it names.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The reference.</returns>
    public async Task<ProofResultBatchData> AnswerAsync<T>(ProofPackageKind kind, string ticket, IReadOnlyCollection<T> rows) where T : class
    {
        var path = Path.Combine(m_root, $"{Guid.NewGuid():N}.answer");
        ProofPackageWriter.Write(path, kind, rows);
        return await AnswerAsync(path, ticket, rows.Count, ProofRunRows.Exports(rows));
    }

    /// <summary>Makes what a node returns for a package of a file that is there.</summary>
    /// <param name="path">The file; it is removed.</param>
    /// <param name="ticket">The ticket it names.</param>
    /// <param name="rows">How many rows it is said to hold.</param>
    /// <param name="exports">The exports it names; null for none.</param>
    /// <returns>The reference.</returns>
    public async Task<ProofResultBatchData> AnswerAsync(string path, string ticket, int rows, List<Guid>? exports = null)
    {
        var answer = new ProofResultBatchData
        {
            Ticket = ticket,
            ResultCount = rows,
            SizeBytes = new FileInfo(path).Length,
            Sha256 = ProofPackageCodec.HashFile(path),
            ResultsBlobId = await Blobs.UploadFileAsync(path),
            Degree = 2,
            PeakBytes = 1 << 20,
            ExportBlobIds = exports
        };
        File.Delete(path);
        return answer;
    }

    /// <summary>An honest node's answer to a package of items, its rows as the test wants them.</summary>
    /// <param name="package">The package.</param>
    /// <param name="row">An item's row; null: accepted, with its export.</param>
    /// <returns>The reference, told to have come back for the package.</returns>
    public async Task<ProofResultBatchData> CheckAsync(ProofBatchData package, Func<ProofItemData, ProofCheckRowData>? row = null)
    {
        var rows = Entries<ProofItemData>(package, ProofPackageKind.Items).Select(row ?? (item => ProofRunRows.Check(package.Ticket, item))).ToList();
        return Bound(package, await AnswerAsync(ProofPackageKind.Rows, package.Ticket, rows));
    }

    /// <summary>Tells a result to have come back for a package, as the platform does.</summary>
    /// <param name="package">The package.</param>
    /// <param name="result">The result.</param>
    /// <returns>The result.</returns>
    public static ProofResultBatchData Bound(ProofBatchData package, ProofResultBatchData result)
    {
        ProofResultBindings.Bind(package, result);
        return result;
    }

    /// <summary>What a node returns for a package it cannot work on.</summary>
    /// <param name="package">The package.</param>
    /// <param name="code">The code.</param>
    /// <returns>The reference, told to have come back for the package.</returns>
    public static ProofResultBatchData Fault(ProofBatchData package, string code)
    {
        return Bound(package, new ProofResultBatchData { Ticket = package.Ticket, FaultCode = code, FaultMessage = "the node could not work on it" });
    }

    /// <summary>The entries of a package the server sent.</summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="package">The package.</param>
    /// <param name="kind">What it holds.</param>
    /// <returns>The entries.</returns>
    public List<T> Entries<T>(ProofBatchData package, ProofPackageKind kind) where T : class
    {
        return ProofPackageReader.Read<T>(Blobs.PathOf(package.EntriesBlobId), kind, package.EntryCount, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);
    }

    /// <summary>Begins a run.</summary>
    /// <param name="items">The set; null: a blob that is never read.</param>
    /// <returns>The ledger.</returns>
    public Task<Guid> BeginAsync(Guid? items = null)
    {
        return ProofLedger.Begin(items ?? Guid.NewGuid(), Options, Blobs).StoreAsync(Folder);
    }

    /// <summary>Takes a fan-out in, as <c>Proof.Take</c> does.</summary>
    /// <param name="run">The run's ledger.</param>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="sent">What was sent.</param>
    /// <param name="returned">What came back.</param>
    /// <returns>The ledger with it, and what the fan-out came to.</returns>
    public Task<(Guid BlobId, ProofLedgerSectionData Section)> TakeAsync(Guid run, ProofFanOut fanOut, IReadOnlyList<ProofBatchData?> sent, IReadOnlyList<ProofResultBatchData?> returned)
    {
        return ProofTake.RunAsync(run, fanOut, sent, returned, Call);
    }

    /// <summary>Reads what came back for a fan-out by itself: what it came to, and its records.</summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="sent">What was sent.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="limit">The most bytes of results it keeps.</param>
    /// <returns>The two.</returns>
    public async Task<(ProofLedgerSectionData Section, List<ProofLedgerRecordData> Records)> IntakeAsync(ProofFanOut fanOut, IReadOnlyList<ProofBatchData?> sent, IReadOnlyList<ProofResultBatchData?> returned,
        long limit = ProofIntakeBounds.FAN_OUT_BYTES)
    {
        var path = ProofLedger.RecordsPath(Folder);
        var section = await new ProofIntake(fanOut, Options, Blobs, limit).RunAsync(sent, returned, Folder, path);
        Assert.That(Directory.GetFiles(Folder), Is.EqualTo(new[] { path }), "the working files are gone");
        Image = File.ReadAllBytes(path);
        File.Delete(path);

        // No records are stored of a fan-out with nothing to send.
        if (section.Entries == 0)
            return (section, []);

        section.BlobId = await Blobs.UploadBytesAsync(Image, "records");
        section.Sha256 = ProofPackageCodec.HashFile(Blobs.PathOf(section.BlobId));
        section.Bytes = Image.Length;
        return (section, await RecordsAsync(section));
    }

    /// <summary>The records of a fan-out.</summary>
    /// <param name="section">The fan-out.</param>
    /// <returns>The records.</returns>
    public async Task<List<ProofLedgerRecordData>> RecordsAsync(ProofLedgerSectionData section)
    {
        using var reader = await ProofLedgerReader.OpenAsync(section, Blobs);
        var records = new List<ProofLedgerRecordData>();
        while (reader.Next() is { } record)
            records.Add(record);

        return records;
    }

    #endregion

    #region IDisposable

    /// <summary>Removes everything.</summary>
    public void Dispose()
    {
        Directory.Delete(m_root, recursive: true);
    }

    #endregion

    #region Properties

    /// <summary>The run's options, resolved.</summary>
    public ProofCheckOptionsData Options { get; }

    /// <summary>The server's blobs.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>The folder of the working files.</summary>
    public string Folder { get; }

    /// <summary>The bytes of the records the last intake wrote.</summary>
    public byte[] Image { get; private set; } = [];

    /// <summary>What the person who started the run was told, in order.</summary>
    public List<string> Stages { get; } = [];

    /// <summary>What an activity works with.</summary>
    public ProofHostCall Call => new(Blobs, Folder, Cancellation, (_, stage) => Stages.Add(stage));

    /// <summary>The job's cancellation.</summary>
    public CancellationToken Cancellation { get; set; }

    #endregion
}
