namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// What a machine's row of a fixed entry is worth.
/// </summary>
internal enum ProofBenchmarkJudgement
{
    /// <summary>The answer every machine must give, with everything a run needs of it.</summary>
    Right,

    /// <summary>No answer, or one a run cannot use: a program that did not come to its end, an acceptance without its export.</summary>
    None,

    /// <summary>Another answer than every machine must give.</summary>
    Wrong
}
