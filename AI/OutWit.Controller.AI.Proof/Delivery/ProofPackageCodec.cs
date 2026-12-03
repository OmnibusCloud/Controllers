using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// The format of a Proof package blob: an eight-byte header (magic, kind, version, two zero bytes)
/// followed by a Brotli stream of frames, each the length of a MemoryPack image (four bytes, low byte
/// first) and the image. Entries travel to a node and rows travel back in this form, as blobs, so the
/// messages that assign the work and report it carry references only. Both ends run the same module
/// (a package names its version), so the format is the controller's own. Exports are not in it: each is
/// a blob of its own (<see cref="ProofExportBlobData"/>), which only the machine that needs it fetches.
/// <para>
/// Nothing is read without a bound: a frame longer than its kind may be, more frames than the
/// reference names, or more bytes in all than a package may unpack to are refused before they are
/// held, and a frame's buffer grows with the bytes that arrive, not with the length its head claims.
/// </para>
/// </summary>
internal static class ProofPackageCodec
{
    #region Constants

    /// <summary>The length of a package's header.</summary>
    public const int HEADER_LENGTH = 8;

    /// <summary>The version of the format, for every kind.</summary>
    public const byte VERSION = 1;

    /// <summary>The length of a frame's head: the length of the image that follows.</summary>
    public const int FRAME_HEAD_LENGTH = sizeof(int);

    /// <summary>Brotli quality 4: text shrinks several times at hundreds of megabytes a second.</summary>
    public const int COMPRESSION_QUALITY = 4;

    /// <summary>The most entries of a package.</summary>
    public const int MAX_ENTRIES = 256;

    /// <summary>
    /// The most bytes of an entry's frame: an item's texts are 80 KiB, its sixteen <c>open</c> entries 16 KiB
    /// and its tags 1 KiB at the most, its other members a few hundred bytes; a text as MemoryPack writes it
    /// is three bytes a character at the most.
    /// </summary>
    public const int MAX_ENTRY_FRAME_BYTES = 512 << 10;

    /// <summary>
    /// The most bytes of a row's frame: its message is 1,024 characters, and the axioms it names are those
    /// of one report line, which is read within 4 MiB.
    /// </summary>
    public const int MAX_ROW_FRAME_BYTES = 8 << 20;

    /// <summary>The most bytes a package of entries may be as a blob: what it unpacks to, and room for a stream that did not shrink.</summary>
    public const long MAX_ENTRIES_BLOB_BYTES = (long)MAX_ENTRIES * (MAX_ENTRY_FRAME_BYTES + FRAME_HEAD_LENGTH) + (1L << 20);

    private const int FIRST_FRAME_BUFFER_BYTES = 64 * 1024;

    private static readonly byte[] MAGIC = "WPRF"u8.ToArray();

    #endregion

    #region Functions

    /// <summary>Writes a package's header.</summary>
    /// <param name="stream">The stream, at its start.</param>
    /// <param name="kind">What its frames are.</param>
    public static void WriteHeader(Stream stream, ProofPackageKind kind)
    {
        stream.Write(MAGIC);
        stream.WriteByte((byte)kind);
        stream.WriteByte(VERSION);
        stream.WriteByte(0);
        stream.WriteByte(0);
    }

    /// <summary>Reads a package's header and holds it to a kind and to the version this module reads.</summary>
    /// <param name="stream">The stream, at its start.</param>
    /// <param name="kind">What the frames must be.</param>
    /// <exception cref="InvalidDataException">The stream is not a package of that kind and version.</exception>
    public static void ReadHeader(Stream stream, ProofPackageKind kind)
    {
        Span<byte> header = stackalloc byte[HEADER_LENGTH];
        if (stream.ReadAtLeast(header, HEADER_LENGTH, throwOnEndOfStream: false) < HEADER_LENGTH || !header[..MAGIC.Length].SequenceEqual(MAGIC))
            throw new InvalidDataException("the blob is not a Proof package");

        if (header[MAGIC.Length] != (byte)kind)
            throw new InvalidDataException("the package is of another kind");

        if (header[MAGIC.Length + 1] != VERSION || header[MAGIC.Length + 2] != 0 || header[MAGIC.Length + 3] != 0)
            throw new InvalidDataException("the package is of another version of the format");
    }

    /// <summary>Opens the compressed stream of frames that follows a header.</summary>
    /// <param name="stream">The stream, past its header.</param>
    /// <returns>A Brotli stream that writes; the caller disposes it, and it leaves the stream open.</returns>
    public static BrotliStream Compressing(Stream stream)
    {
        return new BrotliStream(stream, new BrotliCompressionOptions { Quality = COMPRESSION_QUALITY }, leaveOpen: true);
    }

    /// <summary>Writes one frame.</summary>
    /// <param name="stream">The compressed stream.</param>
    /// <param name="image">The frame's MemoryPack image.</param>
    public static void WriteFrame(Stream stream, ReadOnlySpan<byte> image)
    {
        Span<byte> head = stackalloc byte[FRAME_HEAD_LENGTH];
        BinaryPrimitives.WriteInt32LittleEndian(head, image.Length);

        stream.Write(head);
        stream.Write(image);
    }

    /// <summary>
    /// Reads the next frame of a compressed stream, held to a bound before it is held.
    /// </summary>
    /// <param name="stream">The decompressing stream.</param>
    /// <param name="maxFrameBytes">The most bytes the frame may hold.</param>
    /// <returns>The frame's image; null at the end of the stream, where a frame would start.</returns>
    /// <exception cref="InvalidDataException">The stream is damaged, ends inside a frame, or the frame is longer than the bound.</exception>
    public static byte[]? ReadFrame(Stream stream, int maxFrameBytes)
    {
        var head = new byte[FRAME_HEAD_LENGTH];
        var got = Fill(stream, head, head.Length);
        if (got == 0)
            return null;

        if (got < FRAME_HEAD_LENGTH)
            throw new InvalidDataException("the package ends inside a frame");

        var length = BinaryPrimitives.ReadInt32LittleEndian(head);
        if (length < 0 || length > maxFrameBytes)
            throw new InvalidDataException("a frame of the package is longer than a frame of its kind may be");

        var buffer = new byte[Math.Min(length, FIRST_FRAME_BUFFER_BYTES)];
        var filled = 0;
        while (filled < length)
        {
            if (filled == buffer.Length)
                Array.Resize(ref buffer, (int)Math.Min(length, buffer.Length * 2L));

            var read = Read(stream, buffer, filled, buffer.Length - filled);
            if (read == 0)
                throw new InvalidDataException("the package ends inside a frame");

            filled += read;
        }

        return buffer;
    }

    /// <summary>The SHA-256 of a file's bytes, lower-case hex: the identity of a blob.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The digest.</returns>
    public static string HashFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Whether a text is a SHA-256 as the controller writes one.</summary>
    /// <param name="digest">The text.</param>
    /// <returns>True for 64 lower-case hexadecimal digits.</returns>
    public static bool IsDigest(string? digest)
    {
        return digest is { Length: 64 } && digest.All(char.IsAsciiHexDigitLower);
    }

    #endregion

    #region Tools

    private static int Fill(Stream stream, byte[] buffer, int count)
    {
        var filled = 0;
        while (filled < count)
        {
            var read = Read(stream, buffer, filled, count - filled);
            if (read == 0)
                break;

            filled += read;
        }

        return filled;
    }

    /// <summary>Damage of the stream is the package's; Brotli's word for a stream that is not one is an invalid operation.</summary>
    private static int Read(Stream stream, byte[] buffer, int offset, int count)
    {
        try
        {
            return stream.Read(buffer, offset, count);
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException and not FileNotFoundException)
        {
            throw new InvalidDataException("the package's stream is damaged");
        }
    }

    #endregion
}
