namespace OutWit.Controller.Render.Utils;

/// <summary>
/// What a rendered file is, from its first bytes: the formats Render writes, told apart by their magic
/// numbers, and for OpenEXR whether the file is multipart (the multilayer EXR the pinned Blender 5.1
/// writes). The host uses it to see that a result is what the options asked for: a node whose Render
/// controller predates <c>RenderFormat.EXRMultiLayer</c> does not know the value and writes a PNG.
/// </summary>
internal static class RenderOutputSignature
{
    #region Constants

    /// <summary>The bytes the signature reads: enough for every magic number and the EXR version field.</summary>
    public const int HEAD_LENGTH = 12;

    public const string OPEN_EXR_MULTIPART = "OpenEXR (multipart)";

    public const string OPEN_EXR_SINGLE_PART = "OpenEXR (single part)";

    public const string PNG = "PNG";

    public const string JPEG = "JPEG";

    public const string TIFF = "TIFF";

    public const string WEBP = "WebP";

    public const string UNKNOWN = "not an image Render writes";

    /// <summary>OpenEXR's magic number, 20000630, as its four little-endian bytes.</summary>
    private static readonly byte[] EXR_MAGIC = [0x76, 0x2F, 0x31, 0x01];

    /// <summary>The multipart bit of OpenEXR's version field (bit 12).</summary>
    private const int EXR_MULTIPART_FLAG = 0x1000;

    private static readonly byte[] PNG_MAGIC = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    #endregion

    #region Functions

    /// <summary>
    /// Whether the bytes begin an OpenEXR file.
    /// </summary>
    /// <param name="head">The first bytes of the file (at least 4 to tell).</param>
    /// <returns><c>true</c> for an OpenEXR file of any kind.</returns>
    public static bool IsOpenExr(ReadOnlySpan<byte> head)
    {
        return head.Length >= EXR_MAGIC.Length && head[..EXR_MAGIC.Length].SequenceEqual(EXR_MAGIC);
    }

    /// <summary>
    /// Whether the bytes begin a multipart OpenEXR file: the multilayer EXR of Blender 5.
    /// </summary>
    /// <param name="head">The first bytes of the file (at least 8 to tell).</param>
    /// <returns><c>true</c> for a multipart OpenEXR file.</returns>
    public static bool IsMultipartOpenExr(ReadOnlySpan<byte> head)
    {
        if (!IsOpenExr(head) || head.Length < 8)
            return false;

        var version = head[4] | (head[5] << 8) | (head[6] << 16) | (head[7] << 24);
        return (version & EXR_MULTIPART_FLAG) != 0;
    }

    /// <summary>
    /// Names the kind of file the bytes begin, for a message.
    /// </summary>
    /// <param name="head">The first bytes of the file.</param>
    /// <returns>One of the kind constants of this class.</returns>
    public static string Describe(ReadOnlySpan<byte> head)
    {
        if (IsOpenExr(head))
            return IsMultipartOpenExr(head) ? OPEN_EXR_MULTIPART : OPEN_EXR_SINGLE_PART;

        if (head.Length >= PNG_MAGIC.Length && head[..PNG_MAGIC.Length].SequenceEqual(PNG_MAGIC))
            return PNG;

        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
            return JPEG;

        if (head.Length >= 4 && ((head[0] == 0x49 && head[1] == 0x49 && head[2] == 0x2A && head[3] == 0x00)
                                 || (head[0] == 0x4D && head[1] == 0x4D && head[2] == 0x00 && head[3] == 0x2A)))
            return TIFF;

        if (head.Length >= 12 && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
            && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50)
            return WEBP;

        return UNKNOWN;
    }

    /// <summary>
    /// Reads the first <see cref="HEAD_LENGTH"/> bytes of a file (fewer when the file is shorter).
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The bytes read.</returns>
    public static async Task<byte[]> ReadHeadAsync(string path, CancellationToken cancellationToken = default)
    {
        var buffer = new byte[HEAD_LENGTH];
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: HEAD_LENGTH, useAsync: true);

        var read = 0;
        while (read < buffer.Length)
        {
            var count = await stream.ReadAsync(buffer.AsMemory(read), cancellationToken);
            if (count == 0)
                break;

            read += count;
        }

        return read == buffer.Length ? buffer : buffer[..read];
    }

    #endregion
}
