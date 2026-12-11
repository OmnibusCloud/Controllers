using System.Globalization;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// What one activity's reading of the fan-outs read of the answers' blobs, as the activity logged it: the archives,
/// their bytes and the bytes read from them, and the annotations blobs' reads and their bytes.
/// </summary>
/// <param name="Activity">The activity, as a script names it.</param>
/// <param name="Archives">The archives read.</param>
/// <param name="ArchiveBytes">Their bytes.</param>
/// <param name="ArchiveBytesRead">The bytes read from them.</param>
/// <param name="AnnotationsRead">The reads of annotations blobs (a blob read twice counts twice).</param>
/// <param name="AnnotationBytesRead">The bytes read from annotations blobs.</param>
internal sealed record VisionRigReads(string Activity, long Archives, long ArchiveBytes, long ArchiveBytesRead, long AnnotationsRead, long AnnotationBytesRead)
{
    /// <summary>The bytes read from the archives over their bytes: 1 for one pass over each.</summary>
    public double Factor => ArchiveBytes == 0 ? 0 : (double)ArchiveBytesRead / ArchiveBytes;

    /// <summary>The numbers in one line, for the log.</summary>
    /// <returns>The line.</returns>
    public override string ToString()
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"{Activity} read {Archives} archive(s) of {ArchiveBytes} B in {ArchiveBytesRead} B (x{Factor:0.00}), {AnnotationsRead} annotations read(s) of {AnnotationBytesRead} B");
    }
}
