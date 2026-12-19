using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// Which stages a <c>replay</c> runs (the option <c>stages</c>). The values are the words the
/// options use, in lower case: <c>full</c>, <c>fast</c>, <c>both</c>. The export form takes
/// <c>full</c> only; the compiled form any.
/// </summary>
public enum ProofStages
{
    /// <summary>The full stage: the whole closure replayed from the axioms by two kernels.</summary>
    [JsonStringEnumMemberName("full")]
    Full = 0,

    /// <summary>The compiled form's fast stage only: the project's modules replayed on top of Mathlib's official build.</summary>
    [JsonStringEnumMemberName("fast")]
    Fast = 1,

    /// <summary>Both stages.</summary>
    [JsonStringEnumMemberName("both")]
    Both = 2
}
