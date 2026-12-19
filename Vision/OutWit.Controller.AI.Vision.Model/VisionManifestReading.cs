namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// What <see cref="VisionManifestReader"/> made of a manifest: the manifest, or the word of the first
/// rule it breaks.
/// </summary>
/// <param name="Manifest">The manifest; null when it is refused.</param>
/// <param name="Word">One of <see cref="VisionManifestWords.ALL"/>; null when it is taken.</param>
public sealed record VisionManifestReading(VisionManifestData? Manifest, string? Word);
