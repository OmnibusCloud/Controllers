namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// What <see cref="VisionAnnotationsReader"/> made of one line: the row, or the word of the first
/// rule the line breaks.
/// </summary>
/// <param name="Row">The row; null when the line is refused.</param>
/// <param name="Word">One of <see cref="VisionAnnotationsWords.ROW"/>; null when the row is taken.</param>
public sealed record VisionRowReading(VisionAnnotationRow? Row, string? Word);
