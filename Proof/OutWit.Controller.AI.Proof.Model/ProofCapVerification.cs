using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The verifications of a <c>replay</c> that run under a cap of their own. The values are the words the
/// results state a verification by.
/// </summary>
public enum ProofCapVerification
{
    /// <summary>The challenge elaborated and exported.</summary>
    [JsonStringEnumMemberName("challenge_export")]
    ChallengeExport = 0,

    /// <summary>The profile made from Mathlib's cache.</summary>
    [JsonStringEnumMemberName("profile")]
    Profile = 1,

    /// <summary>The compiled form's files exported.</summary>
    [JsonStringEnumMemberName("export_compiled")]
    ExportCompiled = 2,

    /// <summary>The compiled form's modules replayed (the fast stage).</summary>
    [JsonStringEnumMemberName("fast")]
    Fast = 3,

    /// <summary>The comparator's statement check, axiom audit and replay in Lean's kernel.</summary>
    [JsonStringEnumMemberName("compare")]
    Compare = 4,

    /// <summary>The second kernel's replay of the export.</summary>
    [JsonStringEnumMemberName("kernel")]
    Kernel = 5
}
