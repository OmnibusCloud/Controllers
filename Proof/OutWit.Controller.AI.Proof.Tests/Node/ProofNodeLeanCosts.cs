namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The time the stand-ins of Lean's programs take (<see cref="ProofNodeLeanFake.Costs"/>): those of a machine, as its
/// programs take them while as many run beside each other as it holds.
/// </summary>
/// <param name="Import">A pooled process's import of the profile, before its first item.</param>
/// <param name="Item">An item in a pooled process.</param>
/// <param name="Fresh">A fresh program on an item or a challenge, its own import in it.</param>
/// <param name="Export">An exporter, its own import in it.</param>
/// <param name="Confirm">A comparator.</param>
internal sealed record ProofNodeLeanCosts(TimeSpan Import, TimeSpan Item, TimeSpan Fresh, TimeSpan Export, TimeSpan Confirm = default);
