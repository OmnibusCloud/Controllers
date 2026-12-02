using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// One golden item as the tests run it: its id, its row of the committed list, and the item the
/// language layer assembled, or the layer's refusal.
/// </summary>
internal sealed class ProofLeanGoldenItem
{
    #region Properties

    /// <summary>The item's id.</summary>
    public required string Id { get; init; }

    /// <summary>Its row of the committed list.</summary>
    public required Dictionary<string, string> Row { get; init; }

    /// <summary>The assembled item; null when the layer refused it.</summary>
    public ProofLeanItem? Item { get; init; }

    /// <summary>The layer's refusal code; empty when it took the item.</summary>
    public string Refusal { get; init; } = "";

    /// <summary>The verdict the list states.</summary>
    public string Expected => Row["expect"];

    #endregion
}
