using System.Collections;
using System.Security.Cryptography;
using MemoryPack;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// What the adapters share: the reading of a call's references and of the job's variables, the manifest and the
/// ledger read from their blobs, the upload of a document, and the setting of a value or a collection. A collection
/// is set only as a list of its own (<see cref="TrySetList{T}"/>): a server keeps a job's variables by the type each
/// value has at run time.
/// </summary>
internal static class VisionAdapterTools
{
    #region Constants

    /// <summary>The name the ledger blob is uploaded under.</summary>
    public const string LEDGER_FILE = "vision-ledger.bin";

    #endregion

    #region Functions

    /// <summary>
    /// Logs what an activity's reading of the fan-outs read of the answers' blobs: the archives, their bytes and the
    /// bytes read from them, and the annotations blobs' reads and bytes.
    /// </summary>
    /// <param name="logger">The activity's logger.</param>
    /// <param name="activity">The activity, as a script names it.</param>
    /// <param name="reads">What was read.</param>
    public static void LogReads(ILogger logger, string activity, VisionBlobReads reads)
    {
        logger.LogInformation("{Activity} read {Archives} archive(s) of {ArchiveBytes} bytes in {ArchiveBytesRead} bytes, and {AnnotationsRead} annotations blob read(s) of {AnnotationBytesRead} bytes",
            activity, reads.Archives, reads.ArchiveBytes, reads.ArchiveBytesRead, reads.AnnotationsRead, reads.AnnotationBytesRead);
    }

    /// <summary>Holds a call to its number of arguments.</summary>
    /// <param name="parameters">The call's arguments.</param>
    /// <param name="count">How many it must have.</param>
    /// <exception cref="ArgumentException">It has another number.</exception>
    public static void Expect(IWitParameter[] parameters, int count)
    {
        if (parameters.Length != count)
            throw new ArgumentException($"Expected {count} parameter(s), got {parameters.Length}.");
    }

    /// <summary>Holds a call to one of two numbers of arguments: a script of an earlier Vision.Scripts, and the current one.</summary>
    /// <param name="parameters">The call's arguments.</param>
    /// <param name="earlier">How many an earlier script gives.</param>
    /// <param name="count">How many the current script gives.</param>
    /// <exception cref="ArgumentException">It has another number.</exception>
    public static void Expect(IWitParameter[] parameters, int earlier, int count)
    {
        if (parameters.Length != earlier && parameters.Length != count)
            throw new ArgumentException($"Expected {earlier} or {count} parameter(s), got {parameters.Length}.");
    }

    /// <summary>
    /// Reads the recheck round of a call: the round as the settlement reads it, or, for a script without it
    /// (Vision.Scripts 1.0.0), a round that sent nothing.
    /// </summary>
    /// <param name="plan">The run's chunks.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="rechecks">The chunks it sent; null for a script without it.</param>
    /// <param name="rechecked">What it returned; null for a script without it.</param>
    /// <param name="context">The blobs and the blob ids seen so far.</param>
    /// <param name="cancellation">Ends the reading.</param>
    /// <returns>The round.</returns>
    public static Task<VisionRound> RecheckAsync(VisionPlan plan, IWitVariablesCollection pool, IWitReference? rechecks, IWitReference? rechecked,
        VisionIntakeContext context, CancellationToken cancellation)
    {
        if (rechecks == null || rechecked == null)
            return Task.FromResult(new VisionRound { Name = VisionRunWords.RECHECK, CopiesAsked = VisionRulings.SAMPLE_COPIES, Issued = [] });

        return VisionSettlement.ReadRecheckAsync(plan, Chunks(pool, rechecks, "Rechecks"), Answers(pool, rechecked, "Rechecked"), context, cancellation);
    }

    /// <summary>An argument of a call, which must be a variable of the script.</summary>
    /// <param name="parameters">The call's arguments.</param>
    /// <param name="index">The argument's place.</param>
    /// <param name="name">Its name, for the message.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException">The argument is not a variable.</exception>
    public static IWitReference Reference(IWitParameter[] parameters, int index, string name)
    {
        return parameters[index] as IWitReference ?? throw new ArgumentException($"Parameter '{name}' must be a variable reference.");
    }

    /// <summary>A run's options.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable.</param>
    /// <returns>The options.</returns>
    /// <exception cref="InvalidOperationException">The variable holds no options.</exception>
    public static VisionOptionsData Options(IWitVariablesCollection pool, IWitReference? reference)
    {
        return pool.TryGetValue(reference, out VisionOptionsData? options) && options != null
            ? options
            : throw new InvalidOperationException("Failed to get parameter 'Options': a VisionOptions.");
    }

    /// <summary>The scene a run was given.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable.</param>
    /// <returns>The scene.</returns>
    /// <exception cref="InvalidOperationException">The variable holds no scene.</exception>
    public static RenderSceneRefData Scene(IWitVariablesCollection pool, IWitReference? reference)
    {
        return pool.TryGetValue(reference, out RenderSceneRefData? scene) && scene != null
            ? scene
            : throw new InvalidOperationException("Failed to get parameter 'Scene': a RenderSceneRef.");
    }

    /// <summary>A blob's id.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable.</param>
    /// <param name="name">The argument's name, for the message.</param>
    /// <returns>The id.</returns>
    /// <exception cref="InvalidOperationException">The variable holds no blob.</exception>
    public static Guid Blob(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        if (!pool.TryGetValue(reference, out Guid blobId) || blobId == Guid.Empty)
            throw new InvalidOperationException($"Failed to get parameter '{name}': a Blob.");

        return blobId;
    }

    /// <summary>A sampling rate.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable.</param>
    /// <returns>The rate.</returns>
    /// <exception cref="InvalidOperationException">The variable holds no number.</exception>
    public static double Rate(IWitVariablesCollection pool, IWitReference? reference)
    {
        if (pool.TryGetValue(reference, out double rate))
            return rate;

        return pool.TryGetValue(reference, out int whole) ? whole : throw new InvalidOperationException("Failed to get parameter 'Rate': a Double.");
    }

    /// <summary>A text.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable.</param>
    /// <param name="name">The argument's name, for the message.</param>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidOperationException">The variable holds no text.</exception>
    public static string Text(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        return pool.TryGetValue(reference, out string? text) && text != null ? text : throw new InvalidOperationException($"Failed to get parameter '{name}': a String.");
    }

    /// <summary>The chunks a fan-out sent.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable: a <c>RenderTaskBatchCollection</c>.</param>
    /// <param name="name">The argument's name, for the message.</param>
    /// <returns>The chunks, in their order.</returns>
    public static List<RenderTaskBatchData> Chunks(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        return [.. Items(pool, reference, name).OfType<RenderTaskBatchData>()];
    }

    /// <summary>What a fan-out returned: the very objects the collection holds, which the platform's binding hangs on.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable: a <c>VisionAnswerCollection</c>.</param>
    /// <param name="name">The argument's name, for the message.</param>
    /// <returns>The results, in the order the collection holds them.</returns>
    public static List<RenderAnnotatedBatchData?> Answers(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        return [.. Items(pool, reference, name).Cast<object?>().Select(item => item as RenderAnnotatedBatchData)];
    }

    /// <summary>Reads and holds a run's manifest.</summary>
    /// <param name="blobs">The blob service.</param>
    /// <param name="blobId">The manifest's blob.</param>
    /// <returns>The manifest, and its bytes.</returns>
    /// <exception cref="InvalidOperationException">The manifest is refused: the message names its word.</exception>
    public static async Task<(VisionManifestData Manifest, byte[] Bytes)> ManifestAsync(IWitBlobService blobs, Guid blobId)
    {
        var bytes = await VisionBlobFile.ReadAsync(blobs, blobId, File.ReadAllBytes);
        var reading = VisionManifestReader.Read(bytes);
        return reading.Manifest is { } manifest
            ? (manifest, bytes)
            : throw new InvalidOperationException($"The manifest is refused: it is not a {VisionDocumentWords.MANIFEST} ({reading.Word}).");
    }

    /// <summary>Reads the ledger <c>Vision.Settle</c> wrote.</summary>
    /// <param name="blobs">The blob service.</param>
    /// <param name="blobId">The ledger's blob.</param>
    /// <returns>The ledger.</returns>
    /// <exception cref="InvalidOperationException">The blob is not a ledger.</exception>
    public static async Task<VisionLedgerData> LedgerAsync(IWitBlobService blobs, Guid blobId)
    {
        var bytes = await VisionBlobFile.ReadAsync(blobs, blobId, File.ReadAllBytes);
        return MemoryPackSerializer.Deserialize<VisionLedgerData>(bytes) ?? throw new InvalidOperationException("The ledger blob holds no ledger.");
    }

    /// <summary>Writes a ledger as the blob the documents are written from.</summary>
    /// <param name="blobs">The blob service.</param>
    /// <param name="ledger">The ledger.</param>
    /// <returns>The blob's id.</returns>
    public static Task<Guid> UploadLedgerAsync(IWitBlobService blobs, VisionLedgerData ledger)
    {
        return blobs.UploadBytesAsync(MemoryPackSerializer.Serialize(ledger), LEDGER_FILE);
    }

    /// <summary>The SHA-256 of a blob's bytes, lowercase hex.</summary>
    /// <param name="blobs">The blob service.</param>
    /// <param name="blobId">The blob.</param>
    /// <returns>The digest.</returns>
    public static Task<string> Sha256Async(IWitBlobService blobs, Guid blobId)
    {
        return VisionBlobFile.ReadAsync(blobs, blobId, path =>
        {
            using var stream = File.OpenRead(path);
            return VisionLabelDigest.Hex(SHA256.HashData(stream));
        });
    }

    /// <summary>Sets a variable to a value, and fails the activity when the variable does not take it.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable's name.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="InvalidOperationException">The variable did not take the value.</exception>
    public static void Set<T>(IWitVariablesCollection pool, string? reference, T value)
    {
        if (!pool.TrySetValue(reference, value))
            throw new InvalidOperationException($"Failed to set return value '{reference}'.");
    }

    /// <summary>
    /// Sets a collection variable to a list of the values: the one way an adapter sets a collection. A server keeps a
    /// job's variables by the type each value has at run time, and MemoryPack knows a <see cref="List{T}"/> of the
    /// model's types; it does not know the type the compiler makes of a collection expression typed as an interface,
    /// nor a read-only wrapper, an iterator or a query. So whatever the values are, the variable gets a list of its own.
    /// </summary>
    /// <typeparam name="T">What an item is.</typeparam>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable's name.</param>
    /// <param name="values">The items, in their order.</param>
    /// <returns>True when the variable took them.</returns>
    public static bool TrySetList<T>(IWitVariablesCollection pool, string? reference, IEnumerable<T> values)
    {
        return pool.TrySetCollection(reference, new List<T>(values));
    }

    #endregion

    #region Tools

    private static IEnumerable Items(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        if (!pool.TryGetObject(reference, out var value) || value is not IEnumerable items)
            throw new InvalidOperationException($"Failed to get parameter '{name}': a collection.");

        return items;
    }

    #endregion
}
