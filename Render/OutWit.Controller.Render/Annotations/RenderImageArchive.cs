using System.Buffers.Binary;
using System.Text;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The archive of a chunk's PNGs, written as it goes, the same bytes for the same images: a zip of stored
/// entries (method 0: PNG is already compressed) named <c>images/frame_&lt;frame, 9 digits&gt;.png</c>, in the
/// order they are added (frame order), every entry's time 1980-01-01 00:00 (the earliest a zip can say),
/// no extra fields, no comments, no data descriptors, no 64-bit extensions. An archive over
/// <see cref="MAX_BYTES"/> or with more than <see cref="MAX_ENTRIES"/> entries is refused before it is
/// written (<see cref="RenderAnnotatedFault.ARCHIVE_TOO_LARGE"/>).
/// </summary>
internal sealed class RenderImageArchive
{
    #region Constants

    /// <summary>
    /// The largest archive: 256 MiB.
    /// </summary>
    public const long MAX_BYTES = 256L * 1024 * 1024;

    /// <summary>
    /// The most entries a zip without its 64-bit extensions holds.
    /// </summary>
    public const int MAX_ENTRIES = ushort.MaxValue;

    /// <summary>
    /// The folder of the entries.
    /// </summary>
    public const string ENTRY_FOLDER = "images/";

    private const uint LOCAL_HEADER = 0x04034B50;

    private const uint CENTRAL_HEADER = 0x02014B50;

    private const uint END_OF_CENTRAL_DIRECTORY = 0x06054B50;

    private const ushort VERSION_MADE_BY = 20;

    private const ushort VERSION_NEEDED = 10;

    private const ushort DOS_TIME = 0;

    // 1980-01-01: (year - 1980) << 9 | month << 5 | day.
    private const ushort DOS_DATE = (0 << 9) | (1 << 5) | 1;

    private const int LOCAL_HEADER_BYTES = 30;

    private const int CENTRAL_HEADER_BYTES = 46;

    private const int END_BYTES = 22;

    #endregion

    #region Fields

    private readonly Stream m_output;

    private readonly long m_maxBytes;

    private readonly MemoryStream m_central = new();

    private readonly HashSet<string> m_names = new(StringComparer.Ordinal);

    private long m_written;

    private int m_entries;

    private bool m_finished;

    #endregion

    #region Constructors

    /// <summary>
    /// Starts an archive.
    /// </summary>
    /// <param name="output">Where it is written, from its first byte.</param>
    /// <param name="maxBytes">The largest archive; <see cref="MAX_BYTES"/> unless a test asks for less.</param>
    public RenderImageArchive(Stream output, long maxBytes = MAX_BYTES)
    {
        m_output = output;
        m_maxBytes = Math.Min(maxBytes, MAX_BYTES);
    }

    #endregion

    #region Functions

    /// <summary>
    /// The entry name of a frame's image.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns><c>images/frame_&lt;frame, 9 digits&gt;.png</c>.</returns>
    public static string EntryName(int frame)
    {
        return $"{ENTRY_FOLDER}frame_{frame:D9}.png";
    }

    /// <summary>
    /// Adds an entry, stored.
    /// </summary>
    /// <param name="name">Its name (ASCII).</param>
    /// <param name="data">Its bytes.</param>
    /// <exception cref="RenderAnnotatedFaultException">The archive would be too large (<see cref="RenderAnnotatedFault.ARCHIVE_TOO_LARGE"/>).</exception>
    /// <exception cref="InvalidOperationException">The archive is finished, or the name is not ASCII or comes twice.</exception>
    public void Add(string name, ReadOnlySpan<byte> data)
    {
        if (m_finished)
            throw new InvalidOperationException("The archive is finished.");
        if (!Ascii.IsValid(name) || name.Length == 0 || name.Length > ushort.MaxValue || !m_names.Add(name))
            throw new InvalidOperationException("An entry name must be ASCII and appear once.");

        var nameBytes = Encoding.ASCII.GetBytes(name);
        var projected = m_written + LOCAL_HEADER_BYTES + nameBytes.Length + data.Length
                        + m_central.Length + CENTRAL_HEADER_BYTES + nameBytes.Length + END_BYTES;
        if (m_entries + 1 > MAX_ENTRIES || projected > m_maxBytes)
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.ARCHIVE_TOO_LARGE);

        var crc = RenderCrc32.Compute(data);
        var size = (uint)data.Length;
        var offset = (uint)m_written;

        Span<byte> local = stackalloc byte[LOCAL_HEADER_BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(local, LOCAL_HEADER);
        BinaryPrimitives.WriteUInt16LittleEndian(local[4..], VERSION_NEEDED);
        BinaryPrimitives.WriteUInt16LittleEndian(local[6..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(local[8..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(local[10..], DOS_TIME);
        BinaryPrimitives.WriteUInt16LittleEndian(local[12..], DOS_DATE);
        BinaryPrimitives.WriteUInt32LittleEndian(local[14..], crc);
        BinaryPrimitives.WriteUInt32LittleEndian(local[18..], size);
        BinaryPrimitives.WriteUInt32LittleEndian(local[22..], size);
        BinaryPrimitives.WriteUInt16LittleEndian(local[26..], (ushort)nameBytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(local[28..], 0);
        m_output.Write(local);
        m_output.Write(nameBytes);
        m_output.Write(data);
        m_written += LOCAL_HEADER_BYTES + nameBytes.Length + data.Length;

        Span<byte> central = stackalloc byte[CENTRAL_HEADER_BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(central, CENTRAL_HEADER);
        BinaryPrimitives.WriteUInt16LittleEndian(central[4..], VERSION_MADE_BY);
        BinaryPrimitives.WriteUInt16LittleEndian(central[6..], VERSION_NEEDED);
        BinaryPrimitives.WriteUInt16LittleEndian(central[8..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(central[10..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(central[12..], DOS_TIME);
        BinaryPrimitives.WriteUInt16LittleEndian(central[14..], DOS_DATE);
        BinaryPrimitives.WriteUInt32LittleEndian(central[16..], crc);
        BinaryPrimitives.WriteUInt32LittleEndian(central[20..], size);
        BinaryPrimitives.WriteUInt32LittleEndian(central[24..], size);
        BinaryPrimitives.WriteUInt16LittleEndian(central[28..], (ushort)nameBytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(central[30..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(central[32..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(central[34..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(central[36..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(central[38..], 0);
        BinaryPrimitives.WriteUInt32LittleEndian(central[42..], offset);
        m_central.Write(central);
        m_central.Write(nameBytes);
        m_entries++;
    }

    /// <summary>
    /// Writes the central directory and the end record. Nothing can be added after.
    /// </summary>
    public void Finish()
    {
        if (m_finished)
            return;

        var centralOffset = (uint)m_written;
        var centralSize = (uint)m_central.Length;
        m_central.Position = 0;
        m_central.CopyTo(m_output);

        Span<byte> end = stackalloc byte[END_BYTES];
        BinaryPrimitives.WriteUInt32LittleEndian(end, END_OF_CENTRAL_DIRECTORY);
        BinaryPrimitives.WriteUInt16LittleEndian(end[4..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(end[6..], 0);
        BinaryPrimitives.WriteUInt16LittleEndian(end[8..], (ushort)m_entries);
        BinaryPrimitives.WriteUInt16LittleEndian(end[10..], (ushort)m_entries);
        BinaryPrimitives.WriteUInt32LittleEndian(end[12..], centralSize);
        BinaryPrimitives.WriteUInt32LittleEndian(end[16..], centralOffset);
        BinaryPrimitives.WriteUInt16LittleEndian(end[20..], 0);
        m_output.Write(end);
        m_output.Flush();

        m_written += centralSize + END_BYTES;
        m_finished = true;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The entries added.
    /// </summary>
    public int Entries => m_entries;

    /// <summary>
    /// The bytes written so far; the archive's size once <see cref="Finish"/> is called.
    /// </summary>
    public long Length => m_written;

    #endregion
}
