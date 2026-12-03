using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// Whether the figures of a cap are known at a <c>replay</c>'s preflight. The values are the words of the
/// documents: <c>pending_artifacts</c>, <c>resolved</c>.
/// </summary>
public enum ProofCapState
{
    /// <summary>It depends on an export that does not exist yet: the cap has no figures.</summary>
    [JsonStringEnumMemberName("pending_artifacts")]
    PendingArtifacts = 0,

    /// <summary>The figures are known: a job's own cap, or everything it depends on has its size.</summary>
    [JsonStringEnumMemberName("resolved")]
    Resolved = 1
}
