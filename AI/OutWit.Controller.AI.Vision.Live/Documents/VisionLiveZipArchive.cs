namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>An images archive as its end record and its central directory describe it.</summary>
/// <param name="Entries">The entries in the order of the central directory.</param>
/// <param name="Comment">The archive's comment.</param>
/// <param name="CentralOffset">Where the central directory starts.</param>
internal sealed record VisionLiveZipArchive(IReadOnlyList<VisionLiveZipEntry> Entries, byte[] Comment, long CentralOffset);
