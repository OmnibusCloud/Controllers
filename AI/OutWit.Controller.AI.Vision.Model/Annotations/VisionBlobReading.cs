namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// What <see cref="VisionAnnotationsReader"/> made of a blob: every row, or the word of the first rule
/// the blob or one of its rows breaks, with the line it was found on.
/// </summary>
/// <param name="Rows">The rows, in the blob's order; empty when the blob is refused.</param>
/// <param name="Word">One of <see cref="VisionAnnotationsWords.BLOB"/> or <see cref="VisionAnnotationsWords.ROW"/>; null when the blob is taken.</param>
/// <param name="Line">The refused row's line, from 1; 0 for a word of the blob, and when it is taken.</param>
public sealed record VisionBlobReading(IReadOnlyList<VisionAnnotationRow> Rows, string? Word, int Line)
{
    /// <summary>Whether the blob was taken.</summary>
    public bool Taken => Word == null;
}
