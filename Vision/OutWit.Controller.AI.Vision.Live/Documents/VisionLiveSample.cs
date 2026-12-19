namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>One line of <c>samples.jsonl</c>, as it was read.</summary>
/// <param name="Frame">The frame.</param>
/// <param name="Status">Its status: <c>ok</c>, <c>structural</c>, <c>disputed</c>, <c>no_result</c>.</param>
/// <param name="Structural">The structural word of a frame that failed one; null otherwise.</param>
/// <param name="Shard">The shard that holds the frame; null for a frame left out.</param>
/// <param name="Objects">Its objects; null for a frame left out.</param>
/// <param name="Assurance">How its labels are assured.</param>
/// <param name="Digest">Its label digest; empty when it has none.</param>
internal sealed record VisionLiveSample(int Frame, string Status, string? Structural, string? Shard, int? Objects, string Assurance, string Digest);
