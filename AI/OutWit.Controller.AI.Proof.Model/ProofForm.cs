using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The form of a <c>replay</c>'s project, as its manifest states it. The values are the words of the
/// documents, in lower case: <c>export</c>, <c>compiled</c>.
/// </summary>
public enum ProofForm
{
    /// <summary>A Lean export of the project, made by its lab.</summary>
    [JsonStringEnumMemberName("export")]
    Export = 0,

    /// <summary>The project's compiled files, which the run exports itself.</summary>
    [JsonStringEnumMemberName("compiled")]
    Compiled = 1
}
