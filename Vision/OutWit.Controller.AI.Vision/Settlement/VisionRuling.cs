using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>What the settlement made of a chunk: its entry in the ledger, and the answer the dataset takes.</summary>
/// <param name="Chunk">The chunk as the ledger has it.</param>
/// <param name="Chosen">The answer whose archive and rows the dataset takes; null when nothing settled.</param>
internal sealed record VisionRuling(VisionLedgerChunkData Chunk, VisionCopy? Chosen);
