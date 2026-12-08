using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// Which accepted items of a <c>check</c> run are confirmed on two machines, at least one of them
/// another than the one that checked the item (the option <c>confirm</c>). The values are the words the options use, in lower
/// case: <c>all</c>, <c>sample</c>.
/// </summary>
public enum ProofConfirm
{
    /// <summary>Every accepted item is confirmed on two machines.</summary>
    [JsonStringEnumMemberName("all")]
    All = 0,

    /// <summary>A share of the accepted items is confirmed (the option <c>confirmRate</c>); the rows left out say <c>not_asked</c>.</summary>
    [JsonStringEnumMemberName("sample")]
    Sample = 1
}
