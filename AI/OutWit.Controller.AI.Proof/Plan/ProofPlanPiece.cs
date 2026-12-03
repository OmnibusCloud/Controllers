namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// Items of one challenge key that go into one package: the next ones of the key, in the set's order.
/// </summary>
/// <param name="Group">The key's number: the keys are counted in the order the set first names them.</param>
/// <param name="Package">The package's number, from 0.</param>
/// <param name="Items">How many of the key's items, from the first that no earlier piece took.</param>
internal readonly record struct ProofPlanPiece(int Group, int Package, int Items);
