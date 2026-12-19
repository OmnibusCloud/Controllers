namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>One chunk of a PNG inside an archive.</summary>
/// <param name="Type">Its four-letter type.</param>
/// <param name="Length">Its data's length.</param>
/// <param name="Data">Its data, read only for a chunk Render does not keep (at most 1 MiB of it); empty otherwise.</param>
internal sealed record VisionLivePngChunk(string Type, long Length, byte[] Data);
