using System.Globalization;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// What one reading of a run's fan-outs read of the answers' blobs, for the activity's log: the archives read, their
/// bytes and the bytes read from them (one pass each, <see cref="VisionArchivePass"/>), and the annotations blobs read
/// whole, each time one is read (when an answer is taken, and again when the settlement compares or takes it).
/// </summary>
internal sealed class VisionBlobReads
{
    #region Functions

    /// <summary>Counts one archive's pass.</summary>
    /// <param name="bytes">The archive's bytes.</param>
    /// <param name="read">The bytes the pass read from its file.</param>
    public void Archive(long bytes, long read)
    {
        Archives++;
        ArchiveBytes += bytes;
        ArchiveBytesRead += read;
    }

    /// <summary>Reads an annotations blob whole, and counts it.</summary>
    /// <param name="path">The blob's file.</param>
    /// <returns>Its bytes.</returns>
    public async Task<byte[]> AnnotationsAsync(string path)
    {
        return Count(await File.ReadAllBytesAsync(path));
    }

    /// <summary>Reads an annotations blob whole, and counts it.</summary>
    /// <param name="path">The blob's file.</param>
    /// <returns>Its bytes.</returns>
    public byte[] Annotations(string path)
    {
        return Count(File.ReadAllBytes(path));
    }

    /// <summary>The counts in one line, for a log.</summary>
    /// <returns>The line.</returns>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"{Archives} archive(s) of {ArchiveBytes} bytes read in {ArchiveBytesRead} bytes; {AnnotationsRead} annotations blob read(s) of {AnnotationBytesRead} bytes");
    }

    #endregion

    #region Tools

    private byte[] Count(byte[] bytes)
    {
        AnnotationsRead++;
        AnnotationBytesRead += bytes.Length;
        return bytes;
    }

    #endregion

    #region Properties

    /// <summary>The archives read.</summary>
    public int Archives { get; private set; }

    /// <summary>Their bytes.</summary>
    public long ArchiveBytes { get; private set; }

    /// <summary>The bytes read from them.</summary>
    public long ArchiveBytesRead { get; private set; }

    /// <summary>The reads of annotations blobs: a blob read twice counts twice.</summary>
    public int AnnotationsRead { get; private set; }

    /// <summary>The bytes read from annotations blobs.</summary>
    public long AnnotationBytesRead { get; private set; }

    #endregion
}
