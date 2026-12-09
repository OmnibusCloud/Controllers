using System.Security.Cryptography;
using MemoryPack;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The bytes of a <c>replay</c>'s ledger: a header (magic, version of the format, zero bytes), the SHA-256 of what
/// follows, and the ledger's image. It is the server's own file and is read back as any file is: within a bound, whole
/// or not at all, and held to what a ledger of this controller can say, so that a ledger that was cut, changed, or
/// written by another version ends the activity in words and never gives documents.
/// </summary>
internal static class ProofReplayLedgerFile
{
    #region Constants

    /// <summary>The version of the format.</summary>
    public const byte VERSION = 1;

    /// <summary>The length of the header.</summary>
    public const int HEADER_LENGTH = 8;

    /// <summary>The most bytes of a ledger: a manifest of 20,000 modules, and the rows of their replays in five copies.</summary>
    public const int MAX_BYTES = 128 << 20;

    private static readonly byte[] MAGIC = "WPRR"u8.ToArray();

    #endregion

    #region Functions

    /// <summary>Writes a ledger.</summary>
    /// <param name="path">The file, made anew.</param>
    /// <param name="ledger">The ledger.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    public static void Write(string path, ProofReplayLedgerData ledger)
    {
        var image = MemoryPackSerializer.Serialize(ledger);
        if (image.Length + HEADER_LENGTH + SHA256.HashSizeInBytes > MAX_BYTES)
            throw new InvalidOperationException($"The run's ledger is larger than {MAX_BYTES} bytes.");

        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(MAGIC);
        file.Write([VERSION, 0, 0, 0]);
        file.Write(SHA256.HashData(image));
        file.Write(image);
    }

    /// <summary>Whether a file begins as a replay's ledger does: a <c>check</c> run's has another magic.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when its first bytes are a replay ledger's magic.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    public static bool IsReplay(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var head = new byte[MAGIC.Length];
        return file.Read(head, 0, head.Length) == head.Length && head.AsSpan().SequenceEqual(MAGIC);
    }

    /// <summary>Reads a ledger.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The ledger.</returns>
    /// <exception cref="InvalidOperationException">The file is no ledger this version of the controller wrote, or not all of one.</exception>
    /// <exception cref="IOException">The file could not be read.</exception>
    public static ProofReplayLedgerData Read(string path)
    {
        var length = new FileInfo(path).Length;
        if (length is < HEADER_LENGTH + SHA256.HashSizeInBytes or > MAX_BYTES)
            throw Refused("it is no ledger of a replay");

        var bytes = File.ReadAllBytes(path).AsSpan();
        if (!bytes[..MAGIC.Length].SequenceEqual(MAGIC))
            throw Refused("it is no ledger of a replay");

        if (bytes[MAGIC.Length] != VERSION || bytes[(MAGIC.Length + 1)..HEADER_LENGTH].ContainsAnyExcept((byte)0))
            throw Refused("it is of another version of the format");

        var image = bytes[(HEADER_LENGTH + SHA256.HashSizeInBytes)..];
        if (!SHA256.HashData(image).AsSpan().SequenceEqual(bytes.Slice(HEADER_LENGTH, SHA256.HashSizeInBytes)))
            throw Refused("it is damaged");

        ProofReplayLedgerData? ledger;
        try
        {
            ledger = MemoryPackSerializer.Deserialize<ProofReplayLedgerData>(image);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw Refused("it is not of this controller's form");
        }

        if (ledger == null || Problem(ledger) is { } problem)
            throw Refused(ledger == null ? "it is empty" : Problem(ledger)!);

        return ledger;
    }

    #endregion

    #region Tools

    /// <summary>What a ledger says that no activity of this controller wrote; null for one they can have written.</summary>
    private static string? Problem(ProofReplayLedgerData ledger)
    {
        if (ledger.Version != ControllerBuildInfo.VERSION)
            return "another version of the controller wrote it";

        if (ledger.Inputs?.Manifest is null || ledger.Inputs.Challenge is null || ledger.Inputs.Options is null || ledger.Rounds is null || ledger.Documents is null)
            return "it names no manifest, challenge or options";

        if (ledger.Rounds.Count > ProofReplayStep.ROUNDS.Count || ledger.Rounds.Where((round, place) => round?.Word != ProofReplayStep.ROUNDS[place]).Any())
            return "its rounds are not those of a replay, in their order";

        if (ledger.Rounds.Any(round => !round.Taken))
            return "a round was not taken in";

        return null;
    }

    private static InvalidOperationException Refused(string why)
    {
        return new InvalidOperationException($"The replay's ledger cannot be used: {why}.");
    }

    #endregion
}
