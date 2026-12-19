namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>Where one row, or what was asked of one entry, lies in the spool: a few numbers, so that a million of them can be in memory.</summary>
/// <param name="Index">The entry's index.</param>
/// <param name="Offset">Where its bytes begin.</param>
/// <param name="Length">How many there are; 0: nothing is kept of it.</param>
/// <param name="Package">The place of the entry's package among those sent.</param>
/// <param name="Bound">Whether the platform said which package the row came back for.</param>
internal readonly record struct ProofIntakeRow(int Index, long Offset, int Length, int Package, bool Bound);
