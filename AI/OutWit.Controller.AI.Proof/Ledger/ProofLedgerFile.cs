using System.Security.Cryptography;
using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// The bytes of a run's ledger: a header (magic, version of the format, zero bytes), the SHA-256 of what
/// follows, and the ledger's image. It is the server's own file and is read back as any file is: within a
/// bound, whole or not at all, and held to what a ledger of this controller can say, so that a ledger that was
/// cut, changed, or written by another version ends the activity in words and never gives documents.
/// </summary>
internal static class ProofLedgerFile
{
    #region Constants

    /// <summary>The version of the format.</summary>
    public const byte VERSION = 1;

    /// <summary>The length of the header.</summary>
    public const int HEADER_LENGTH = 8;

    /// <summary>The most bytes of a ledger: it holds numbers and words a fan-out, and the run's options.</summary>
    public const int MAX_BYTES = 1 << 20;

    private static readonly byte[] MAGIC = "WPRL"u8.ToArray();

    #endregion

    #region Functions

    /// <summary>Writes a ledger.</summary>
    /// <param name="path">The file, made anew.</param>
    /// <param name="ledger">The ledger.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    public static void Write(string path, ProofLedgerData ledger)
    {
        var image = MemoryPackSerializer.Serialize(ledger);
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(MAGIC);
        file.Write([VERSION, 0, 0, 0]);
        file.Write(SHA256.HashData(image));
        file.Write(image);
    }

    /// <summary>Reads a ledger.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The ledger.</returns>
    /// <exception cref="InvalidOperationException">The file is no ledger this version of the controller wrote, or not all of one.</exception>
    /// <exception cref="IOException">The file could not be read.</exception>
    public static ProofLedgerData Read(string path)
    {
        var length = new FileInfo(path).Length;
        if (length is < HEADER_LENGTH + SHA256.HashSizeInBytes or > MAX_BYTES)
            throw Refused("it is no ledger of a run");

        var bytes = File.ReadAllBytes(path).AsSpan();
        if (!bytes[..MAGIC.Length].SequenceEqual(MAGIC))
            throw Refused("it is no ledger of a run");

        if (bytes[MAGIC.Length] != VERSION || bytes[(MAGIC.Length + 1)..HEADER_LENGTH].ContainsAnyExcept((byte)0))
            throw Refused("it is of another version of the format");

        var image = bytes[(HEADER_LENGTH + SHA256.HashSizeInBytes)..];
        if (!SHA256.HashData(image).AsSpan().SequenceEqual(bytes.Slice(HEADER_LENGTH, SHA256.HashSizeInBytes)))
            throw Refused("it is damaged");

        ProofLedgerData? ledger;
        try
        {
            ledger = MemoryPackSerializer.Deserialize<ProofLedgerData>(image);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw Refused("it is not of this controller's form");
        }

        if (ledger == null || Problem(ledger) is not null)
            throw Refused(ledger == null ? "it is empty" : Problem(ledger)!);

        return ledger;
    }

    #endregion

    #region Tools

    /// <summary>What a ledger says that no activity of this controller wrote; null for one they can have written.</summary>
    private static string? Problem(ProofLedgerData ledger)
    {
        if (ledger.Version != ControllerBuildInfo.VERSION)
            return "another version of the controller wrote it";

        if (ledger.ItemsBlobId == Guid.Empty || ledger.Options is null || ledger.Sections is null || ledger.Documents is null || ProofCheckOptionsRules.Check(ledger.Options).Count > 0
            || !ledger.Options.Is(ProofCheckOptionsRules.Resolve(ledger.Options)))
            return "it names no set, or options no run has";

        if (ledger.Sections.Count > ProofFanOut.ALL.Count || ledger.Sections.Where((section, place) => !IsSection(section, ProofFanOut.ALL[place])).Any())
            return "its fan-outs are not those of a run, in their order";

        // The seed is drawn with the repairs: before them there is none, behind them there is.
        if (ledger.Documents.Count == 0 && ledger.Sections.Count > ProofFanOut.REPAIRS.Place != ProofPackageCodec.IsDigest(ledger.Seed))
            return "it has no seed of the samples where one is due, or one before its time";

        return ledger.Documents.Count == 0 || (ledger.Sections.Count == 0 && ledger.Documents.Select(document => document?.Word).SequenceEqual(ProofRunDocuments.ALL)
                                                                           && ledger.Documents.TrueForAll(document => document.BlobId != Guid.Empty && ProofPackageCodec.IsDigest(document.Sha256)))
            ? null
            : "its documents are not those of a run";
    }

    private static bool IsSection(ProofLedgerSectionData? section, ProofFanOut fanOut)
    {
        return section is { Rejected: not null, Faults: not null, Failures: not null, Packages: >= 0, Entries: >= 0 } && section.Word == fanOut.Word
               && (section.Entries == 0 ? section.BlobId == Guid.Empty : section.BlobId != Guid.Empty && ProofPackageCodec.IsDigest(section.Sha256) && section.Bytes > 0);
    }

    private static InvalidOperationException Refused(string why)
    {
        return new InvalidOperationException($"The run's ledger cannot be used: {why}.");
    }

    #endregion
}
