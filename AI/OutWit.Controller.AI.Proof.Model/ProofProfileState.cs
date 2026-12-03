using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// Where the profile a <c>replay</c> runs on comes from, at its preflight. The values are the words of the
/// documents: <c>to_make</c>, <c>pinned</c>.
/// </summary>
public enum ProofProfileState
{
    /// <summary>The run makes it, on two machines.</summary>
    [JsonStringEnumMemberName("to_make")]
    ToMake = 0,

    /// <summary>It is the profile of the <c>check</c> runs, pinned in the controller.</summary>
    [JsonStringEnumMemberName("pinned")]
    Pinned = 1
}
