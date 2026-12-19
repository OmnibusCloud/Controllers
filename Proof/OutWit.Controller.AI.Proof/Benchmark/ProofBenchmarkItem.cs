using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// One item of the benchmark's fixed set: its texts, and the verdict every machine must come to.
/// </summary>
/// <param name="Id">Its name.</param>
/// <param name="Challenge">The challenge.</param>
/// <param name="Solution">The solution.</param>
/// <param name="Verdict">The verdict.</param>
internal sealed record ProofBenchmarkItem(string Id, string Challenge, string Solution, ProofCheckVerdict Verdict);
